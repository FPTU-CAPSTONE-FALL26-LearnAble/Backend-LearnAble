using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories;

public class LearnAbleDbContext : DbContext
{
    public LearnAbleDbContext(DbContextOptions<LearnAbleDbContext> options)
        : base(options)
    {
    }

    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Major> Majors => Set<Major>();
    public DbSet<Specialization> Specializations => Set<Specialization>();
    public DbSet<Curriculum> Curriculums => Set<Curriculum>();

    public DbSet<LecturerProfile> LecturerProfiles => Set<LecturerProfile>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();

    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Syllabus> Syllabi => Set<Syllabus>();
    public DbSet<Topic> Topics => Set<Topic>();

    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<CourseSection> CourseSections => Set<CourseSection>();

    public DbSet<LearningMaterial> LearningMaterials => Set<LearningMaterial>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LearnAbleDbContext).Assembly);
    }
}
