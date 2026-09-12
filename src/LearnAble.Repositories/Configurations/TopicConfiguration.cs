using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class TopicConfiguration : IEntityTypeConfiguration<Topic>
{
    public void Configure(EntityTypeBuilder<Topic> builder)
    {
        builder.ToTable("topic");

        builder.HasKey(t => t.TopicId);
        builder.Property(t => t.TopicId).HasColumnName("topic_id");
        builder.Property(t => t.SubjectId).HasColumnName("subject_id").IsRequired();
        builder.Property(t => t.SyllabusId).HasColumnName("syllabus_id");

        builder.Property(t => t.TopicCode).HasColumnName("topic_code").HasMaxLength(30);
        builder.Property(t => t.TopicName).HasColumnName("topic_name").IsRequired().HasMaxLength(200);
        builder.Property(t => t.Description).HasColumnName("description");
        builder.Property(t => t.DisplayOrder).HasColumnName("display_order").HasDefaultValue((short)1).HasSentinel((short)1);
        builder.Property(t => t.IsActive).HasColumnName("is_active").HasDefaultValue(true).HasSentinel(true);
        builder.Property(t => t.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(t => t.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasIndex(t => new { t.SubjectId, t.TopicCode }).IsUnique();
        builder.HasIndex(t => t.SubjectId);

        builder.HasOne(t => t.Subject)
            .WithMany(s => s.Topics)
            .HasForeignKey(t => t.SubjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(t => t.Syllabus)
            .WithMany(s => s.Topics)
            .HasForeignKey(t => t.SyllabusId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasData(TopicSeedData.GetSeedTopics());
    }
}
