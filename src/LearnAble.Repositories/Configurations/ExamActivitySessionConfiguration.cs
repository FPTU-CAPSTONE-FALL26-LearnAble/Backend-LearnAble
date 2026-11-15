using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamActivitySessionConfiguration : IEntityTypeConfiguration<ExamActivitySession>
{
    public void Configure(EntityTypeBuilder<ExamActivitySession> builder)
    {
        builder.ToTable("exam_activity_session", table =>
        {
            table.HasCheckConstraint("ck_activity_session_schema", "schema_version = 1");
            table.HasCheckConstraint("ck_activity_session_time_basis", "time_basis IN ('ServerAnchored','ClientReported','Unknown')");
        });
        builder.HasKey(session => session.SessionId);
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
        builder.Property(session => session.TimeBasis).HasMaxLength(30);
        builder.HasOne(session => session.Attempt).WithMany().HasForeignKey(session => session.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<University>().WithMany().HasForeignKey(session => session.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasAlternateKey(session => new { session.SessionId, session.AttemptId });
        builder.HasIndex(session => new { session.AttemptId, session.ClientSessionId }).IsUnique();
        builder.HasIndex(session => session.ExpiresAt);
    }
}
