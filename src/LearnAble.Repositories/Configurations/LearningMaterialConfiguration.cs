using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class LearningMaterialConfiguration : IEntityTypeConfiguration<LearningMaterial>
{
    public void Configure(EntityTypeBuilder<LearningMaterial> builder)
    {
        builder.ToTable("learning_material");

        builder.HasKey(lm => lm.MaterialId);
        builder.Property(lm => lm.MaterialId).HasColumnName("material_id");
        builder.Property(lm => lm.TopicId).HasColumnName("topic_id").IsRequired();
        builder.Property(lm => lm.UploadedBy).HasColumnName("uploaded_by").IsRequired();

        builder.Property(lm => lm.UploaderRole).HasColumnName("uploader_role").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.UserRole.Lecturer).HasSentinel(Enums.UserRole.Lecturer);


        builder.Property(lm => lm.Title).HasColumnName("title").IsRequired().HasMaxLength(250);
        builder.Property(lm => lm.Description).HasColumnName("description");

        builder.Property(lm => lm.MaterialType).HasColumnName("material_type").HasConversion<string>().HasMaxLength(20)
            .IsRequired();

        builder.Property(lm => lm.FileUrl).HasColumnName("file_url").IsRequired().HasMaxLength(500);
        builder.Property(lm => lm.FileName).HasColumnName("file_name").IsRequired().HasMaxLength(255);
        builder.Property(lm => lm.MimeType).HasColumnName("mime_type").HasMaxLength(100);
        builder.Property(lm => lm.FileSizeBytes).HasColumnName("file_size_bytes");
        builder.Property(lm => lm.PageCount).HasColumnName("page_count");

        builder.Property(lm => lm.OcrStatus).HasColumnName("ocr_status").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.OcrStatus.Pending).HasSentinel(Enums.OcrStatus.Pending);

        builder.Property(lm => lm.OcrText).HasColumnName("ocr_text");
        builder.Property(lm => lm.IsTtsReady).HasColumnName("is_tts_ready").HasDefaultValue(false).HasSentinel(false);
        builder.Property(lm => lm.IndexingStatus).HasColumnName("indexing_status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Enums.IndexingStatus.Pending).HasSentinel(Enums.IndexingStatus.Pending);
        builder.Property(lm => lm.ProcessingError).HasColumnName("processing_error");

        builder.Property(lm => lm.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.MaterialStatus.Draft).HasSentinel(Enums.MaterialStatus.Draft);

        builder.Property(lm => lm.UploadedAt).HasColumnName("uploaded_at").HasDefaultValueSql("now()");
        builder.Property(lm => lm.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.Property(lm => lm.UniversityId).HasColumnName("university_id");
        builder.Property(lm => lm.Bucket).HasColumnName("bucket").HasMaxLength(63);
        builder.Property(lm => lm.ObjectKey).HasColumnName("object_key").HasMaxLength(1024);
        builder.Property(lm => lm.FileSha256).HasColumnName("file_sha256").HasMaxLength(64);
        builder.Property(lm => lm.TextSha256).HasColumnName("text_sha256").HasMaxLength(64);
        builder.Property(lm => lm.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.HasIndex(lm => new { lm.UniversityId, lm.FileSha256 }).IsUnique().HasFilter("file_sha256 IS NOT NULL");
        builder.HasIndex(lm => new { lm.UniversityId, lm.TextSha256 }).IsUnique().HasFilter("text_sha256 IS NOT NULL");
        builder.HasOne<University>().WithMany().HasForeignKey(lm => lm.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(lm => lm.TopicId);
        builder.HasIndex(lm => lm.UploadedBy);

        builder.HasOne(lm => lm.Topic)
            .WithMany(t => t.LearningMaterials)
            .HasForeignKey(lm => lm.TopicId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(lm => lm.UploadedByUser)
            .WithMany(u => u.UploadedLearningMaterials)
            .HasForeignKey(lm => new { lm.UploadedBy, lm.UploaderRole })
            .HasPrincipalKey(u => new { u.UserId, u.Role })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(LearningMaterialSeedData.GetSeedLearningMaterials());
    }
}
