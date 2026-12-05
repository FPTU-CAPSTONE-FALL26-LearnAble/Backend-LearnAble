using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class StudentPhotoConfiguration : IEntityTypeConfiguration<StudentPhoto>
{
    public void Configure(EntityTypeBuilder<StudentPhoto> builder)
    {
        builder.ToTable("student_photo");
        builder.HasKey(x => x.StudentId);
        builder.HasOne(x => x.Student).WithOne(x => x.Photo).HasForeignKey<StudentPhoto>(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Upload).WithOne().HasForeignKey<StudentPhoto>(x => x.UploadId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UploadedBy).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Revision).IsConcurrencyToken();
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}

public sealed class AccountImportPhotoConfiguration : IEntityTypeConfiguration<AccountImportPhoto>
{
    public void Configure(EntityTypeBuilder<AccountImportPhoto> builder)
    {
        builder.ToTable("account_import_photo");
        builder.HasKey(x => x.PhotoId);
        builder.HasOne<University>().WithMany().HasForeignKey(x => x.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Batch).WithMany(x => x.Photos).HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.BatchId, x.RowNumber }).IsUnique();
        builder.HasIndex(x => new { x.Status, x.ExpiresAt });
        builder.Property(x => x.Revision).IsConcurrencyToken();
        builder.Property(x => x.Bucket).HasMaxLength(255);
        builder.Property(x => x.ObjectKey).HasMaxLength(1024);
        builder.Property(x => x.ContentType).HasMaxLength(100);
        builder.Property(x => x.ContentSha256).HasMaxLength(64);
        builder.Property(x => x.Status).HasMaxLength(20);
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}
