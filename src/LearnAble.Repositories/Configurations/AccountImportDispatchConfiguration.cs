using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class AccountImportDispatchConfiguration : IEntityTypeConfiguration<AccountImportDispatch>
{
    public void Configure(EntityTypeBuilder<AccountImportDispatch> builder)
    {
        builder.ToTable("account_import_outbox");
        builder.HasKey(x => x.MessageId);
        builder.HasIndex(x => x.BatchId).IsUnique();
        builder.HasIndex(x => new { x.PublishedAt, x.AvailableAt });
        builder.HasOne<AccountImportBatch>().WithOne().HasForeignKey<AccountImportDispatch>(x => x.BatchId).OnDelete(DeleteBehavior.Cascade);
    }
}
