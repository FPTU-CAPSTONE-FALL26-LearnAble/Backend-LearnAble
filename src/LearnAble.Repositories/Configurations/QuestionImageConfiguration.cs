using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class QuestionImageConfiguration : IEntityTypeConfiguration<QuestionImage>
{
    public void Configure(EntityTypeBuilder<QuestionImage> builder)
    {
        builder.ToTable("question_image", table =>
        {
            table.HasCheckConstraint("ck_question_image_file", "content_type IN ('image/jpeg','image/png','image/webp') AND size_bytes > 0 AND size_bytes <= 5242880 AND content_sha256 ~ '^[0-9a-f]{64}$'");
            table.HasCheckConstraint("ck_question_image_dimensions", "width > 0 AND height > 0 AND width <= 8192 AND height <= 8192 AND width::bigint * height <= 20000000");
            table.HasCheckConstraint("ck_question_image_description", "length(trim(description)) BETWEEN 1 AND 2000 AND display_order > 0");
        });
        builder.HasKey(image => image.ImageId);
        builder.Property(image => image.Bucket).HasMaxLength(255);
        builder.Property(image => image.ObjectKey).HasMaxLength(1024);
        builder.Property(image => image.OriginalFileName).HasMaxLength(255);
        builder.Property(image => image.ContentType).HasMaxLength(30);
        builder.Property(image => image.ContentSha256).HasMaxLength(64);
        builder.Property(image => image.Description).HasMaxLength(2000);
        builder.HasOne(image => image.Question).WithMany(question => question.Images).HasForeignKey(image => image.QuestionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(image => new { image.QuestionId, image.DisplayOrder }).IsUnique();
        builder.HasIndex(image => new { image.Bucket, image.ObjectKey }).IsUnique();
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}
