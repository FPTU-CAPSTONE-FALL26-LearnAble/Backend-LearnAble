namespace LearnAble.BE.Repositories.Entities;

public sealed class FaceSignInConsent
{
    public Guid UserId { get; set; }
    public Guid UniversityId { get; set; }
    public bool Enabled { get; set; }
    public int PolicyVersion { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public DateTimeOffset ChangedAt { get; set; }
}

public sealed class FaceEmbedding
{
    public Guid UserId { get; set; }
    public Guid UniversityId { get; set; }
    public Guid PhotoRevision { get; set; }
    public Guid ConsentRevision { get; set; }
    public string ModelVersion { get; set; } = "";
    public string Status { get; set; } = "Ready";
    public string? EncryptedVector { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class FaceSignInTicket
{
    public string Purpose { get; set; } = "Exam";
    public string TicketHash { get; set; } = "";
    public Guid UserId { get; set; }
    public Guid UniversityId { get; set; }
    public Guid PhotoRevision { get; set; }
    public Guid ConsentRevision { get; set; }
    public long SecurityVersion { get; set; }
    public string ModelVersion { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed class FaceSignInAttempt
{
    public string Purpose { get; set; } = "Exam";
    public double? LivenessScore { get; set; }
    public string? LivenessModelVersion { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UniversityId { get; set; }
    public Guid? UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string ClientIp { get; set; } = "";
    public string Outcome { get; set; } = "";
    public string Reason { get; set; } = "";
    public string ModelVersion { get; set; } = "";
    public int CandidateCount { get; set; }
    public double? BestScore { get; set; }
    public double? SecondScore { get; set; }
}
