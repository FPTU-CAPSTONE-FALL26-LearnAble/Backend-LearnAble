using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class ExamOperationConfiguration : IEntityTypeConfiguration<ExamOperation>
{
    public void Configure(EntityTypeBuilder<ExamOperation> builder)
    {
        builder.ToTable("exam_operation");
        builder.HasKey(x => new { x.AttemptId, x.OperationId });
        builder.Property(x => x.AttemptId).HasColumnName("attempt_id");
        builder.Property(x => x.OperationId).HasColumnName("operation_id");
        builder.Property(x => x.OperationType).HasColumnName("operation_type").HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.ExamQuestionId).HasColumnName("exam_question_id");
        builder.Property(x => x.RequestHash).HasColumnName("request_hash").IsRequired();
        builder.Property(x => x.HashVersion).HasColumnName("hash_version");
        builder.Property(x => x.AcceptedRevision).HasColumnName("accepted_revision");
        builder.Property(x => x.ResponsePayload).HasColumnName("response_payload").IsRequired().HasColumnType("jsonb");
        builder.Property(x => x.ProcessedAt).HasColumnName("processed_at");
        builder.HasOne(x => x.Attempt).WithMany().HasForeignKey(x => x.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AttemptQuestionSnapshot>().WithMany().HasForeignKey(x => new { x.AttemptId, x.ExamQuestionId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.AttemptId, x.ExamQuestionId }).HasDatabaseName("ix_exam_operation_attempt_question").HasFilter("exam_question_id IS NOT NULL");
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_exam_operation_shape",
            "octet_length(request_hash) = 32 AND ((operation_type = 'SaveAnswer' AND exam_question_id IS NOT NULL AND accepted_revision > 0)"
            + " OR (operation_type = 'Submit' AND exam_question_id IS NULL AND accepted_revision IS NULL))"
        ));
    }
}
