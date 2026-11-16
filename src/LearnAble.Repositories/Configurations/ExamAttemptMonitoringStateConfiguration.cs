using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamAttemptMonitoringStateConfiguration : IEntityTypeConfiguration<ExamAttemptMonitoringState>
{
    public void Configure(EntityTypeBuilder<ExamAttemptMonitoringState> builder)
    {
        builder.ToTable("exam_attempt_monitoring_states", table =>
        {
            table.HasCheckConstraint("ck_monitoring_sequence", "\"SequenceNumber\" > 0");
            table.HasCheckConstraint("ck_monitoring_camera", "\"CameraStatus\" IN ('Recording','PermissionDenied','DeviceUnavailable','Stopped','Unknown')");
        });
        builder.HasKey(state => state.AttemptId);
        builder.HasIndex(state => state.LastSeenAt);
        builder.Property(state => state.CameraStatus).HasMaxLength(32).IsRequired();
        builder.HasOne(state => state.Attempt).WithOne().HasForeignKey<ExamAttemptMonitoringState>(state => state.AttemptId).OnDelete(DeleteBehavior.Cascade);
    }
}
