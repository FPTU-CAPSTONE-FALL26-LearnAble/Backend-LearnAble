using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class QuestionOptionConfiguration : IEntityTypeConfiguration<QuestionOption>
{
    public void Configure(EntityTypeBuilder<QuestionOption> builder)
    {
        builder.ToTable("question_option");

        builder.HasKey(o => o.OptionId);
        builder.Property(o => o.OptionId).HasColumnName("option_id");
        builder.Property(o => o.QuestionId).HasColumnName("question_id").IsRequired();

        builder.Property(o => o.Content).HasColumnName("content").IsRequired();
        builder.Property(o => o.IsCorrect).HasColumnName("is_correct").HasDefaultValue(false).HasSentinel(false);
        builder.Property(o => o.DisplayOrder).HasColumnName("display_order").IsRequired();
        builder.Property(o => o.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");

        builder.HasIndex(o => new { o.QuestionId, o.DisplayOrder }).IsUnique();
        builder.HasIndex(o => o.QuestionId);

        builder.HasOne(o => o.Question)
            .WithMany(q => q.Options)
            .HasForeignKey(o => o.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasData(QuestionSeedData.GetSeedQuestionOptions());
    }
}
