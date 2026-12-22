namespace LearnAble.BE.Services.DTOs;

public sealed record FaceSignInStatusDto(bool Enabled, int PolicyVersion, string PhotoStatus);
public sealed record FaceMatchDto(string Ticket, DateTimeOffset ExpiresAt, string DisplayName, string UniversityName);
public sealed record FaceImageResult(string FaceCheck, float[]? Vector);

public enum FaceLivenessResult { NotChecked, Passed, Failed }
