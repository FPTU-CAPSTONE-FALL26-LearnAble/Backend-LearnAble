using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class CodingJobDispatchConfiguration : IEntityTypeConfiguration<CodingJobDispatch>
{
    public void Configure(EntityTypeBuilder<CodingJobDispatch> builder)
    {
        builder.ToTable("coding_job_outbox");
        builder.HasKey(x => x.MessageId);
        builder.HasIndex(x => new { x.SubmissionId, x.StepVersion }).IsUnique();
        builder.HasIndex(x => new { x.PublishedAt, x.AvailableAt });
        builder.HasOne(x => x.Submission).WithMany().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Cascade);
    }
}
