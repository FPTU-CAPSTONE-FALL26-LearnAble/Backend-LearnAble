using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.ToTable(
            "question",
            t => t.HasCheckConstraint(
            "ck_question_essay_fields",
            "(max_words IS NULL OR max_words > 0) AND (question_type = 'Essay' OR (reference_answer IS NULL AND grading_criteria IS NULL AND max_words IS NULL))"
        )
        );
        builder.Property(question => question.ImageRevision).HasColumnName("image_revision").IsConcurrencyToken();
        builder.Property(q => q.ExamTypeId).HasColumnName("exam_type_id").IsRequired();
        builder.HasOne(q => q.ExamType).WithMany().HasForeignKey(q => q.ExamTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(q => q.ExamTypeId);
        builder.HasKey(q => q.QuestionId);
        builder.Property(q => q.QuestionId).HasColumnName("question_id");
        builder.Property(q => q.TopicId).HasColumnName("topic_id").IsRequired();
        builder.Property(q => q.CreatedBy).HasColumnName("created_by").IsRequired();
        builder.Property(q => q.CreatorRole).HasColumnName("creator_role").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Enums.UserRole.Lecturer).HasSentinel(Enums.UserRole.Lecturer);
        builder.Property(q => q.ReferenceAnswer).HasColumnName("reference_answer");
        builder.Property(q => q.GradingCriteria).HasColumnName("grading_criteria");
        builder.Property(q => q.AnswerFormat).HasColumnName("answer_format").HasMaxLength(20);
        builder.ToTable("question", table => table.HasCheckConstraint("ck_question_answer_format",
            "(answer_format IS NULL OR (question_type = 'Essay' AND answer_format IN ('Text','PlantUml'))) AND (answer_format IS DISTINCT FROM 'PlantUml' OR max_words IS NULL)"));
        builder.Property(q => q.MaxWords).HasColumnName("max_words");
        builder.Property(q => q.CodingConfigurationJson).HasColumnName("coding_configuration").HasColumnType("jsonb");
        builder.ToTable("question", table => table.HasCheckConstraint("ck_question_coding_configuration",
            "coding_configuration IS NULL OR question_type = 'Coding'"));
        builder.Property(q => q.Purpose).HasColumnName("purpose").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Enums.QuestionPurpose.Official);
        builder.ToTable(t => t.HasCheckConstraint("ck_question_purpose", "purpose IN (\'Official\',\'Practice\')"));
        builder.HasIndex(q => new { q.ExamTypeId, q.TopicId, q.Purpose, q.Status });
        builder.Property(q => q.Content).HasColumnName("content").IsRequired();
        builder.Property(q => q.QuestionType).HasColumnName("question_type").HasConversion<string>().HasMaxLength(20).IsRequired();
        // No store default on purpose: with one, EF treats Easy (the CLR default) as "unset"
        // and silently stores Medium. The entity's own initializer supplies the Medium default.
        builder.Property(q => q.Difficulty).HasColumnName("difficulty").HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(q => q.DefaultScore).HasColumnName("default_score").HasColumnType("numeric(4,2)").HasDefaultValue(1.00m).HasSentinel(1.00m);
        builder.Property(q => q.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Enums.QuestionStatus.Draft).HasSentinel(Enums.QuestionStatus.Draft);
        builder.Property(q => q.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(q => q.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
        builder.HasIndex(q => q.TopicId);
        builder.HasOne(q => q.Topic).WithMany(t => t.Questions).HasForeignKey(q => q.TopicId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(q => q.CreatedByUser).WithMany(u => u.CreatedQuestions).HasForeignKey(q => new { q.CreatedBy, q.CreatorRole }).HasPrincipalKey(u => new { u.UserId, u.Role }).OnDelete(DeleteBehavior.Restrict);
        builder.HasData(QuestionSeedData.GetSeedQuestions());
    }
}
