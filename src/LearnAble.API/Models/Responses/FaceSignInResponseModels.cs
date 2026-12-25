namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record FaceMatchResponseModel(string Ticket, DateTimeOffset ExpiresAt, string DisplayName, string UniversityName, string UserCode = "");
public sealed record FaceSignInStatusResponseModel(bool Enabled, int PolicyVersion, string PhotoStatus);
