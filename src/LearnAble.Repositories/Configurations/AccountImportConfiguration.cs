using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace LearnAble.BE.Repositories.Configurations;

public sealed class AccountImportBatchConfiguration : IEntityTypeConfiguration<AccountImportBatch>
{
    public void Configure(EntityTypeBuilder<AccountImportBatch> builder)
    {
        builder.ToTable("account_import_batch", table =>
        {
            table.HasCheckConstraint("ck_account_import_role", "role IN ('Student','Lecturer','Examiner','Staff')");
            table.HasCheckConstraint("ck_account_import_status", "status IN ('Preview','Invalid','Queued','Processing','Committed','Rejected','Expired')");
            table.HasCheckConstraint("ck_account_import_lease", "status <> 'Processing' OR (lease_id IS NOT NULL AND lease_until IS NOT NULL)");
            table.HasCheckConstraint("ck_account_import_expiry", "expires_at > created_at");
            table.HasCheckConstraint("ck_account_import_counts", "total_rows > 0 AND error_rows >= 0 AND error_rows <= total_rows");
        });
        builder.HasKey(batch => batch.BatchId);
        builder.Property(batch => batch.Revision).IsConcurrencyToken();
        builder.Property(batch => batch.Role).HasMaxLength(20);
        builder.Property(batch => batch.Status).HasMaxLength(20);
        builder.Property(batch => batch.SourceHash).HasMaxLength(64);
        builder.Property(batch => batch.FailureCode).HasMaxLength(64);
        builder.HasOne<University>().WithMany().HasForeignKey(batch => batch.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(batch => batch.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(batch => new { batch.CreatedBy, batch.OperationId }).IsUnique().HasFilter("operation_id IS NOT NULL");
        builder.HasIndex(batch => new { batch.Status, batch.LeaseUntil, batch.CreatedAt });
        builder.HasIndex(batch => batch.ExpiresAt);
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}
public sealed class AccountImportRowConfiguration : IEntityTypeConfiguration<AccountImportRow>
{
    public void Configure(EntityTypeBuilder<AccountImportRow> builder)
    {
        builder.ToTable("account_import_row");
        builder.HasKey(row => row.RowId);
        builder.Property(row => row.Status).HasMaxLength(20);
        builder.HasIndex(row => new { row.BatchId, row.RowNumber }).IsUnique();
        builder.HasOne(row => row.Batch).WithMany(batch => batch.Rows).HasForeignKey(row => row.BatchId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(row => row.UserId).OnDelete(DeleteBehavior.Restrict);
        foreach (var property in builder.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}
