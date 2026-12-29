using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class LearningAssistantService(
    IAssistantRepository repository, IUniversityAccessContext access, IKnowledgeRetriever retriever,
    IAssistantModelClient model, IExternalSearchService web, IOptions<LearningAssistantSettings> options,
    ILogger<LearningAssistantService> logger) : ILearningAssistantService
{
    private LearningAssistantSettings Settings => options.Value;
    public async Task<AssistantConversationDto> GetRealtimeContextAsync(Guid conversationId, CancellationToken ct)
    {
        var conversation = await OwnedAsync(conversationId, ct);
        await ValidateContextAsync(conversation.SubjectId, conversation.ActiveMaterialId, conversation.ActiveSlideNumber, ct);
        var actor = Actor();
        var since = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        if (!Settings.DisableRateLimits &&
            await repository.CountDailyTurnsAsync(actor.Student, actor.University, since, ct) >= Settings.MaxDailyTurns)
        {
            throw Error(AssistantError.RateLimited, "Daily assistant limit reached. Please try again tomorrow.");
        }
        return Map(conversation);
    }
    public async Task<string> GetSpeechTextAsync(Guid conversationId, Guid messageId, CancellationToken ct)
    {
        var conversation = await OwnedAsync(conversationId, ct);
        var message = await repository.GetMessageAsync(conversationId, messageId, ct);
        if (message is null || message.Role != "assistant")
            throw Error(AssistantError.NotFound, "Assistant answer not found.");
        if (message.Status != "completed" || string.IsNullOrWhiteSpace(message.Content))
            throw Error(AssistantError.NotReady, "The answer is not ready for speech.");
        if (!await repository.CitationsCurrentAsync(conversation.UniversityId, conversation.SubjectId, message.Citations.ToList(), ct))
            throw Error(AssistantError.NotReady, "Source material has changed or is no longer available.");
        return message.Content;
    }

    private (Guid Student, Guid University) Actor()
    {
        if (access.Role != "Student" || access.UserId is not { } student || access.UniversityId is not { } university ||
            student == Guid.Empty || university == Guid.Empty || access.IsSystemAdministrator)
            throw Error(AssistantError.Forbidden, "Only authenticated students can use the learning assistant.");
        return (student, university);
    }
    private async Task AuthorizeAsync(Guid subject, CancellationToken ct)
    {
        var actor = Actor();
        if (!await repository.HasCourseAccessAsync(actor.Student, actor.University, subject, ct))
            throw Error(AssistantError.Forbidden, "Subject is not available in your curriculum.");
    }
    private async Task<AssistantConversation> OwnedAsync(Guid id, CancellationToken ct)
    {
        var actor = Actor();
        var conversation = await repository.GetOwnedAsync(actor.Student, actor.University, id, ct);
        if (conversation is null || conversation.CreatedAt < DateTimeOffset.UtcNow.AddDays(-Settings.RetentionDays))
            throw Error(AssistantError.NotFound, "Conversation not found.");
        await AuthorizeAsync(conversation.SubjectId, ct);
        return conversation;
    }
    private async Task ValidateContextAsync(Guid subject, Guid? material, int? slide, CancellationToken ct)
    {
        if (slide is <= 0 || (slide.HasValue && !material.HasValue) || material == Guid.Empty)
            throw Error(AssistantError.Invalid, "A positive slide number requires a material.");
        if (!material.HasValue) return;
        var actor = Actor();
        var document = await repository.GetMaterialAsync(actor.University, subject, material.Value, ct)
            ?? throw Error(AssistantError.NotFound, "Published material not found in this subject.");
        if (document.IndexingStatus != IndexingStatus.Completed)
            throw Error(AssistantError.NotReady, "The material is not ready for assistant retrieval.");
        if (!await repository.HasIndexedContextAsync(actor.University, subject, material.Value, slide, ct))
            throw Error(slide.HasValue ? AssistantError.NotFound : AssistantError.NotReady, "The selected material/slide is not present in the current published index.");
    }

    public async Task<AssistantConversationDto> CreateAsync(StartAssistantConversationRequest request, CancellationToken ct)
    {
        if (request.CourseId == Guid.Empty || request.Language is not ("vi" or "en"))
            throw Error(AssistantError.Invalid, "A subject and language vi/en are required.");
        await AuthorizeAsync(request.CourseId, ct);
        await ValidateContextAsync(request.CourseId, request.MaterialId, request.SlideNumber, ct);
        var actor = Actor();
        var conversation = new AssistantConversation
        {
            UniversityId = actor.University,
            StudentId = actor.Student,
            SubjectId = request.CourseId,
            ActiveMaterialId = request.MaterialId,
            ActiveSlideNumber = request.SlideNumber,
            Language = request.Language
        };
        repository.Add(conversation);
        await repository.SaveAsync(ct);
        return Map(conversation);
    }

    public async Task<IReadOnlyList<AssistantConversationDto>> ListAsync(Guid courseId, int page, int size, CancellationToken ct)
    {
        Page(page, size);
        if (courseId == Guid.Empty) throw Error(AssistantError.Invalid, "A subject is required.");
        await AuthorizeAsync(courseId, ct);
        var actor = Actor();
        return (await repository.ListAsync(actor.Student, actor.University, courseId, page, size, ct))
            .Where(c => c.CreatedAt >= DateTimeOffset.UtcNow.AddDays(-Settings.RetentionDays)).Select(Map).ToList();
    }

    public async Task<IReadOnlyList<AssistantHistoryDto>> HistoryAsync(Guid conversationId, int page, int size, CancellationToken ct)
    {
        Page(page, size);
        var conversation = await OwnedAsync(conversationId, ct);
        var history = await repository.HistoryAsync(conversationId, page, size, ct);
        // Revalidate old course evidence so archived/replaced material cannot reenter model context.
        foreach (var message in history)
        {
            if (!await repository.CitationsCurrentAsync(conversation.UniversityId, conversation.SubjectId, message.Citations.ToList(), ct))
            {
                message.Content = conversation.Language == "vi" ? "Tài liệu nguồn đã thay đổi hoặc không còn khả dụng." : "Source material has changed or is no longer available.";
                message.Citations.Clear();
            }
        }
        return history.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Select(Map).ToList();
    }

    public async Task DeleteAllAsync(CancellationToken ct)
    {
        var actor = Actor();
        await repository.SoftDeleteAllAsync(actor.Student, actor.University, DateTimeOffset.UtcNow, ct);
    }

    public async Task DeleteAsync(Guid conversationId, CancellationToken ct)
    {
        var conversation = await OwnedAsync(conversationId, ct);
        conversation.DeletedAt = DateTimeOffset.UtcNow;
        conversation.UpdatedAt = DateTimeOffset.UtcNow;
        conversation.Revision = Guid.NewGuid();
        await repository.SaveAsync(ct);
    }

    public async Task<AssistantAnswerDto> AskAsync(Guid conversationId, AskAssistantRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 2000 ||
            request.SearchMode is not ("auto" or "course_only" or "web_enabled"))
            throw Error(AssistantError.Invalid, "Message must contain 1–2000 characters and a supported search mode.");
        if (request.PublicSearchQuery is not null && !PublicQuery(request.PublicSearchQuery))
            throw Error(AssistantError.Invalid, "Use a short public topic query without URLs, contact details, identifiers or instructions.");
        var conversation = await OwnedAsync(conversationId, ct);
        var material = request.Context is null ? conversation.ActiveMaterialId : request.Context.MaterialId;
        var slide = request.Context is null ? conversation.ActiveSlideNumber : request.Context.SlideNumber;
        await ValidateContextAsync(conversation.SubjectId, material, slide, ct);
        var actor = Actor();
        var userMessageId = Guid.NewGuid();
        if (request.VoiceCorrelation is { } voice)
        {
            // Reuse the user message's primary key to reserve this turn in the same transaction.
            // Version 8 distinguishes these derived UUIDs from random version 4 message IDs.
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(
                $"learnable-assistant-voice-turn-v1:{conversation.Id:D}:{voice.SessionId:D}:{voice.TurnId:D}"));
            hash[6] = (byte)((hash[6] & 0x0F) | 0x80);
            hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
            userMessageId = new Guid(hash.AsSpan(0, 16), bigEndian: true);
            if (await repository.GetMessageAsync(conversation.Id, userMessageId, ct) is not null)
            {
                throw Error(AssistantError.Conflict, "This voice turn was already submitted.");
            }
        }
        await repository.RecoverInterruptedAsync(conversation.Id, DateTimeOffset.UtcNow.AddMinutes(-10), ct);
        var recent = await repository.HistoryAsync(conversation.Id, 1, Settings.HistoryMessages, ct);
        if (recent.Any(m => m.Status == "pending"))
            throw Error(AssistantError.Conflict, "Another answer is still being generated for this conversation.");
        var since = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        var enforceDailyLimit = !Settings.DisableRateLimits;
        if (enforceDailyLimit &&
            await repository.CountDailyTurnsAsync(actor.Student, actor.University, since, ct) >= Settings.MaxDailyTurns)
            throw Error(AssistantError.RateLimited, "Daily assistant limit reached. Please try again tomorrow.");
        // Reserve a turn before paid calls, including failed turns. Revision rejects overlapping writes.
        var user = new AssistantMessage
        {
            Id = userMessageId,
            Conversation = conversation,
            ConversationId = conversation.Id,
            Content = request.Message.Trim(),
            SearchMode = request.SearchMode
        };
        var answer = new AssistantMessage
        {
            Conversation = conversation,
            ConversationId = conversation.Id,
            Role = "assistant",
            Status = "pending",
            SearchMode = request.SearchMode,
            CreatedAt = user.CreatedAt.AddTicks(1),
            Model = Settings.Model
        };
        conversation.ActiveMaterialId = material;
        conversation.ActiveSlideNumber = slide;
        conversation.UpdatedAt = DateTimeOffset.UtcNow;
        conversation.Revision = Guid.NewGuid();
        repository.Add(user);
        repository.Add(answer);
        if (!enforceDailyLimit)
            await repository.SaveAsync(ct);
        else if (!await repository.ReserveTurnAsync(actor.Student, actor.University, since, Settings.MaxDailyTurns, ct))
            throw Error(AssistantError.RateLimited, "Daily assistant limit reached. Please try again tomorrow.");
        var limitations = new List<string>();
        var embeddingCalls = 0;
        var searchCalls = 0;
        var retrievalElapsed = TimeSpan.Zero;
        var embeddingElapsed = TimeSpan.Zero;
        var generationElapsed = TimeSpan.Zero;
        var retrievalStatus = "not_run";
        try
        {
            var history = new List<AssistantHistoryDto>();
            foreach (var h in recent.Where(m => m.Status == "completed").OrderBy(m => m.CreatedAt))
            {
                if (await repository.CitationsCurrentAsync(actor.University, conversation.SubjectId, h.Citations.ToList(), ct))
                    history.Add(Map(h));
            }
            var retrievalQuery = request.Message.Trim();
            var timer = Stopwatch.StartNew();
            var refersToSlide = Regex.IsMatch(request.Message, "this slide|slide này|trang này",
                RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
            var needsSlide = refersToSlide && (!material.HasValue || !slide.HasValue);
            var evidence = new List<AssistantEvidence>();
            if (!needsSlide)
            {
                await RetrieveAsync(retrievalQuery, evidence);
                Tool(answer, "search_course_kb", timer.ElapsedMilliseconds, true, evidence.Count);

                var previousQuestion = history.LastOrDefault(h => h.Role == "user")?.Content;
                if (evidence.Count == 0 && previousQuestion is not null && previousQuestion != retrievalQuery)
                {
                    timer.Restart();
                    var contextualQuery = previousQuestion[..Math.Min(previousQuestion.Length, 800)] + "\n" + retrievalQuery;
                    await RetrieveAsync(contextualQuery, evidence);
                    Tool(answer, "search_course_kb", timer.ElapsedMilliseconds, true, evidence.Count);
                }
            }
            var enough = evidence.Count >= Settings.MinimumEvidenceChunks;
            var publicQuery = request.PublicSearchQuery?.Trim();
            var wantsWeb = !enough || (request.SearchMode == "web_enabled" && publicQuery is not null);
            if (!needsSlide && request.SearchMode != "course_only" && wantsWeb)
            {
                if (!Settings.WebEnabled)
                    limitations.Add(Local(conversation, "Tìm kiếm web chưa được bật trên hệ thống.", "Web search is disabled on this server."));
                else if (Settings.TrustedDomains.Length == 0)
                    limitations.Add(Local(conversation, "Hệ thống chưa cấu hình danh sách nguồn web được phép.", "No trusted web domains are configured."));
                else
                {
                    if (publicQuery is null && request.SearchMode == "web_enabled" && !refersToSlide &&
                        CanExtractPublicTopic(retrievalQuery))
                    {
                        timer.Restart();
                        try
                        {
                            var extracted = await model.ExtractPublicTopicAsync(retrievalQuery, ct);
                            answer.InputTokens += extracted.InputTokens;
                            answer.OutputTokens += extracted.OutputTokens;
                            var topic = extracted.Topic?.Trim();
                            if (topic is not null && PublicQuery(topic) && retrievalQuery.Contains(topic, StringComparison.Ordinal))
                                publicQuery = topic;
                            Tool(answer, "extract_public_topic", timer.ElapsedMilliseconds, true, publicQuery is null ? 0 : 1);
                        }
                        catch (LearningAssistantException)
                        {
                            Tool(answer, "extract_public_topic", timer.ElapsedMilliseconds, false, 0, "topic_extraction_unavailable");
                        }
                    }
                    if (publicQuery is null)
                    {
                        limitations.Add(request.SearchMode == "web_enabled"
                            ? Local(conversation, "Chưa xác định được chủ đề công khai để tìm trên web.", "No public topic could be identified for web search.")
                            : Local(conversation, "Nhập chủ đề công khai vào ô tìm kiếm web để tra cứu.", "Enter a public topic to search the web."));
                    }
                    else
                    {
                        timer.Restart();
                        try
                        {
                            var external = await web.SearchAsync(publicQuery, ct);
                            evidence.AddRange(external.Evidence);
                            answer.UsedWebSearch = true;
                            answer.InputTokens += external.InputTokens;
                            answer.OutputTokens += external.OutputTokens;
                            Tool(answer, "search_external_web", timer.ElapsedMilliseconds, true, external.Evidence.Count);
                        }
                        catch (LearningAssistantException)
                        {
                            Tool(answer, "search_external_web", timer.ElapsedMilliseconds, false, 0, "search_unavailable");
                            limitations.Add(Local(conversation, "Tìm kiếm web hiện không khả dụng.", "Web search is unavailable."));
                        }
                    }
                }
            }
            if (evidence.Count == 0)
            {
                answer.Content = Local(conversation, "Chưa tìm thấy nguồn hỗ trợ trong tài liệu môn học. Bạn có thể nêu rõ chủ đề hoặc chọn tài liệu/slide cần giải thích.",
                    "No supporting course material was found. Please clarify the topic or select a material/slide.");
                answer.EvidenceStatus = "insufficient";
                if (needsSlide) answer.Content = Local(conversation, "Bạn muốn giải thích slide nào? Hãy chọn tài liệu và số slide.",
                    "Which slide would you like explained? Please select a material and slide number.");
            }
            else
            {
                timer.Restart();
                var input = new AssistantModelInput(request.Message, conversation.Language, history, evidence, material, slide)
                {
                    IsVoiceTurn = request.VoiceCorrelation is not null
                };
                AssistantGeneration generated;
                try { generated = await model.GenerateAsync(input, ct); }
                finally { generationElapsed = timer.Elapsed; }
                answer.InputTokens += generated.InputTokens;
                answer.OutputTokens += generated.OutputTokens;
                var sources = ValidateGeneration(generated, evidence);
                answer.Content = string.Join("\n\n", generated.Passages.Select(p =>
                    (p.Type switch
                    {
                        "course_material" => Local(conversation, "Từ tài liệu môn học:\n", "From your course materials:\n"),
                        "external_web" => Local(conversation, "Thông tin bổ sung từ nguồn bên ngoài:\n", "Additional external information:\n"),
                        "generated_example" => Local(conversation, "Ví dụ hoặc câu hỏi luyện tập do AI tạo:\n", "AI-generated example or practice question:\n"),
                        _ => string.Empty
                    }) + p.Text.Trim() + (p.SourceIds.Count > 0 ? " [" + string.Join(", ", p.SourceIds) + "]" : string.Empty)));
                answer.EvidenceStatus = generated.Sufficient && enough ? "supported" : sources.Count > 0 ? "partial" : "insufficient";
                foreach (var source in sources) answer.Citations.Add(Citation(source.Source));
                Tool(answer, "generate_answer", timer.ElapsedMilliseconds, true, sources.Count);
            }
            await AuthorizeAsync(conversation.SubjectId, ct);
            if (!await repository.CitationsCurrentAsync(actor.University, conversation.SubjectId, answer.Citations.ToList(), ct))
                throw Error(AssistantError.Conflict, "Source material changed during generation. Please retry.");
            answer.Status = "completed";
            if (limitations.Count > 0) answer.Content += "\n\n" + string.Join("\n", limitations);
            conversation.UpdatedAt = DateTimeOffset.UtcNow;
            conversation.Revision = Guid.NewGuid();
            await repository.SaveAsync(ct);
            logger.LogInformation("Assistant completed {MessageId}: sources {SourceIds}, input {InputTokens}, output {OutputTokens}",
                answer.Id, string.Join(",", answer.Citations.Select(c => c.SourceId)), answer.InputTokens, answer.OutputTokens);
            return new AssistantAnswerDto(answer.Id, answer.Content, answer.EvidenceStatus, answer.Citations.Select(Source).ToList(),
                answer.UsedWebSearch, new AssistantUsageDto(answer.Model, answer.InputTokens, answer.OutputTokens, null), limitations);
        }
        catch (Exception exception)
        {
            answer.Status = ct.IsCancellationRequested ? "interrupted" : "failed";
            answer.Content = string.Empty;
            answer.Citations.Clear();
            Tool(answer, "assistant_turn", 0, false, 0, ct.IsCancellationRequested ? "cancelled" : "generation_failed");
            // Do not use the aborted HTTP token when recording failure.
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await repository.SaveAsync(cleanup.Token); }
            catch (Exception cleanupError) when (cleanupError is not OutOfMemoryException)
            { logger.LogWarning("Assistant status persistence failed for {MessageId}", answer.Id); }
            logger.LogWarning("Assistant turn failed for {MessageId}: {Code}", answer.Id, exception is LearningAssistantException e ? e.Error.ToString() : "dependency_failure");
            throw;
        }
        finally
        {
            if (request.VoiceCorrelation is { } correlation)
            {
                logger.LogInformation(
                    "Assistant voice retrieval session {VoiceSessionId} turn {VoiceTurnId} status {RetrievalStatus} embedding calls {EmbeddingCalls} course search calls {CourseSearchCalls} elapsed {RetrievalElapsedMs} ms including embedding {EmbeddingMs} ms; generation {GenerationMs} ms",
                    correlation.SessionId, correlation.TurnId, retrievalStatus, embeddingCalls, searchCalls,
                    retrievalElapsed.TotalMilliseconds, embeddingElapsed.TotalMilliseconds, generationElapsed.TotalMilliseconds);
            }
        }

        async Task RetrieveAsync(string query, List<AssistantEvidence> evidence)
        {
            var started = Stopwatch.GetTimestamp();
            try
            {
                embeddingCalls++;
                AssistantEmbedding embedding;
                try { embedding = await model.EmbedAsync(query, ct); }
                finally { embeddingElapsed += Stopwatch.GetElapsedTime(started); }
                answer.InputTokens += embedding.Tokens;
                searchCalls++;
                evidence.AddRange(await retriever.SearchAsync(actor.Student, actor.University, conversation.SubjectId,
                    embedding.Vector, material, slide, ct));
                retrievalStatus = "completed";
            }
            catch
            {
                retrievalStatus = ct.IsCancellationRequested ? "cancelled" : "failed";
                throw;
            }
            finally
            {
                retrievalElapsed += Stopwatch.GetElapsedTime(started);
            }
        }
    }

    public static IReadOnlyList<AssistantEvidence> ValidateGeneration(AssistantGeneration generation, IReadOnlyList<AssistantEvidence> evidence)
    {
        if (generation.Passages is null || generation.Passages.Count is < 1 or > 12 ||
            generation.Passages.Any(p => p is null || p.SourceIds is null || string.IsNullOrWhiteSpace(p.Text)) ||
            string.IsNullOrWhiteSpace(generation.Text) || generation.Text.Length > 12000 ||
            Regex.IsMatch(generation.Text, @"https?://|www\.|<[^>]+>|\[|\]|(?:slide|page|trang)\s*\d+", RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100)))
            throw Error(AssistantError.InvalidGeneration, "The generated answer could not be verified.");
        var ids = generation.SourceIds.Distinct(StringComparer.Ordinal).ToList();
        if (ids.Any(id => !evidence.Any(e => e.Source.Id == id)) || (generation.Sufficient && ids.Count == 0))
            throw Error(AssistantError.InvalidGeneration, "The generated citations could not be verified.");
        foreach (var passage in generation.Passages)
        {
            if (passage.Type is not ("course_material" or "external_web" or "generated_example" or "limitation") ||
                (passage.Type == "limitation" ? passage.SourceIds.Count != 0 : passage.SourceIds.Count == 0) ||
                (passage.Type is "course_material" or "external_web" && passage.SourceIds.Any(id => evidence.Single(e => e.Source.Id == id).Source.Type != passage.Type)))
                throw Error(AssistantError.InvalidGeneration, "The generated source labels could not be verified.");
        }
        return ids.Select(id => evidence.Single(e => e.Source.Id == id)).ToList();
    }
    public static bool PublicQuery(string query) => query.Length is >= 3 and <= 240 &&
        Regex.IsMatch(query, @"^[\p{L}\p{M}0-9 ,?'()+\-]+$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)) &&
        !Regex.IsMatch(query, @"\d{5,}|bearer|password|token|secret", RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));

    private static bool CanExtractPublicTopic(string question) => PublicQuery(question) &&
        !Regex.IsMatch(question,
            @"\b(?:mã sinh viên|mssv|sđt|số điện thoại|địa chỉ|mật khẩu|(?:tôi|em|mình) tên|tên (?:của )?(?:tôi|em|mình)|lớp (?:của )?(?:tôi|em|mình)|my (?:name|email|address|phone|student id|class)|student id|phone number|email)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    private static void Page(int page, int size)
    {
        if (page is < 1 or > 10000 || size is < 1 or > 100) throw Error(AssistantError.Invalid, "Invalid pagination.");
    }
    private static string Local(AssistantConversation c, string vi, string en) => c.Language == "vi" ? vi : en;
    private static LearningAssistantException Error(AssistantError error, string message) => new(error, message);
    private static AssistantConversationDto Map(AssistantConversation c) => new(c.Id, c.SubjectId, c.ActiveMaterialId, c.ActiveSlideNumber, c.Language, c.CreatedAt, c.UpdatedAt);
    private static AssistantHistoryDto Map(AssistantMessage m) => new(m.Id, m.Role, m.Content, m.Status, m.EvidenceStatus, m.Citations.Select(Source).ToList(), m.CreatedAt);
    private static AssistantSourceDto Source(AssistantCitation c) => new(c.SourceId, c.SourceType, c.Title, c.Url, c.MaterialId, c.ChunkId, c.DocumentVersion, c.PageNumber, c.SlideNumber, c.RetrievedAt);
    private static AssistantCitation Citation(AssistantSourceDto s) => new()
    { SourceId = s.Id, SourceType = s.Type, Title = s.Title, Url = s.Url, MaterialId = s.MaterialId, ChunkId = s.ChunkId, DocumentVersion = s.DocumentVersion, PageNumber = s.PageNumber, SlideNumber = s.SlideNumber, RetrievedAt = s.RetrievedAt };
    private static void Tool(AssistantMessage m, string tool, long latency, bool success, int count, string? code = null) =>
        m.Tools.Add(new AssistantToolInvocation { ToolName = tool, LatencyMs = latency, Success = success, ResultCount = count, SanitizedErrorCode = code });
}

