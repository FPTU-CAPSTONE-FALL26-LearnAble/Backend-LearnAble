using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExternalSearchService
{
    // Only an explicit public query is accepted. No private evidence, identity or history is available here.
    Task<AssistantSearchResult> SearchAsync(string publicQuery, CancellationToken ct);
}

