using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class AttemptAnswerConfiguration : IEntityTypeConfiguration<AttemptAnswer>
{
    public void Configure(EntityTypeBuilder<AttemptAnswer> builder)
    {
        builder.ToTable("attempt_answer");
        builder.HasKey(x => new { x.AttemptId, x.ExamQuestionId });
        builder.Property(x => x.AttemptId).HasColumnName("attempt_id");
        builder.Property(x => x.ExamQuestionId).HasColumnName("exam_question_id");
        builder.Property(x => x.AnswerPayload).HasColumnName("answer_payload").IsRequired().HasColumnType("jsonb");
        builder.Property(x => x.Revision).HasColumnName("revision");
        builder.Property(x => x.LastOperationId).HasColumnName("last_operation_id");
        builder.Property(x => x.ServerSavedAt).HasColumnName("server_saved_at");
        // Shared composite key: an answer can only belong to a question frozen into the same attempt.
        builder.HasOne(x => x.Question).WithOne().HasForeignKey<AttemptAnswer>(x => new { x.AttemptId, x.ExamQuestionId }).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("ck_attempt_answer_revision", "revision > 0"));
    }
}
