using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;

namespace LearnAble.BE.Services.Implementations;

public partial class AuthService
{
    private readonly IFaceSignInRepository? _faceRepository;
    private readonly IFaceSignInService? _faceService;
    private readonly FaceSignInSettings _faceSettings;

    public Task<AuthResultDto?> ConfirmFaceAsync(string ticket, string clientIp, CancellationToken ct) => ConfirmFaceCoreAsync(ticket, clientIp, "Exam", ct);
    public Task<AuthResultDto?> ConfirmWebFaceAsync(string ticket, string clientIp, CancellationToken ct) => ConfirmFaceCoreAsync(ticket, clientIp, "Web", ct);

    private async Task<AuthResultDto?> ConfirmFaceCoreAsync(string ticket, string clientIp, string purpose, CancellationToken ct)
    {
        if (_faceRepository is null || !(purpose == "Web" ? _faceService?.WebAvailable == true : _faceService?.Available == true))
            throw FaceSignInException.Unavailable();
        if (ticket.Length != 64 || !ticket.All(Uri.IsHexDigit))
        {
            await LogFaceRefusalAsync("MalformedTicket", null, clientIp, ct, purpose);
            return null;
        }
        var hash = FaceSignInService.HashTicket(ticket);
        var pending = await _faceRepository.TicketAsync(hash, ct);
        if (pending is null || pending.ExpiresAt <= _time.GetUtcNow() || pending.Purpose != purpose)
        {
            await LogFaceRefusalAsync(pending is null ? "TicketMissingOrUsed" : pending.Purpose != purpose ? "TicketPurposeMismatch" : "TicketExpired", pending, clientIp, ct, purpose);
            return null;
        }
        await using (var transaction = await _faceRepository.BeginConfirmationAsync(ct))
        {
            await _refreshTokenRepository.LockUserAsync(pending.UserId);
            var user = await _userRepository.GetByIdAsync(pending.UserId);
            var eligible = await _faceRepository.EligibleAsync(pending, _time.GetUtcNow(), _faceSettings.CandidateLeadMinutes, _faceSettings.ModelVersion, ct);
            if (user is not null && user.Role == UserRole.Student && CanSignInWithGoogle(user) && eligible &&
                pending.ModelVersion == _faceSettings.ModelVersion &&
                await _faceRepository.ConsumeTicketAsync(hash, _time.GetUtcNow(), ct))
            {
                await StartSessionAsync(user);
                var result = await IssueTokensAsync(user);
                await _faceRepository.LogAsync(new FaceSignInAttempt
                {
                    CreatedAt = _time.GetUtcNow(),
                    UserId = user.UserId,
                    UniversityId = user.UniversityId,
                    ClientIp = clientIp.Length <= 64 ? clientIp : "unknown",
                    ModelVersion = _faceSettings.ModelVersion,
                    Outcome = "Confirmed",
                    Reason = "SessionIssued",
                    Purpose = purpose
                }, ct);
                if (transaction is not null) await transaction.CommitAsync(ct);
                return result;
            }
        }
        // Retain the refusal after rollback without changing the existing login session.
        await LogFaceRefusalAsync("EligibilityChangedOrUsed", pending, clientIp, ct, purpose);
        return null;
    }

    private Task LogFaceRefusalAsync(string reason, FaceSignInTicket? ticket, string clientIp, CancellationToken ct, string purpose) =>
        _faceRepository!.LogAsync(new FaceSignInAttempt
        {
            CreatedAt = _time.GetUtcNow(),
            UserId = ticket?.UserId,
            UniversityId = ticket?.UniversityId,
            ClientIp = clientIp.Length <= 64 ? clientIp : "unknown",
            ModelVersion = _faceSettings.ModelVersion,
            Outcome = "Rejected",
            Reason = reason,
            Purpose = purpose
        }, ct);
}
