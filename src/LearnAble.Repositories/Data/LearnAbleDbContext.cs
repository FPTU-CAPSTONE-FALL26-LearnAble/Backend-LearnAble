using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories;

public class LearnAbleDbContext : DbContext
{
    public LearnAbleDbContext(DbContextOptions<LearnAbleDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");

            entity.HasKey(u => u.UserId);
            entity.Property(u => u.UserId).HasColumnName("User_ID");

            entity.Property(u => u.FullName).HasColumnName("Full_Name").IsRequired().HasMaxLength(200);
            entity.Property(u => u.Dob).HasColumnName("DOB");
            entity.Property(u => u.Gender).HasColumnName("Gender").HasMaxLength(20);
            entity.Property(u => u.PhoneNumber).HasColumnName("Phone_Number").HasMaxLength(20);
            entity.Property(u => u.Address).HasColumnName("Address").HasMaxLength(500);

            entity.Property(u => u.Email).HasColumnName("Email").IsRequired().HasMaxLength(256);
            entity.HasIndex(u => u.Email).IsUnique(); // Unique key
            entity.Property(u => u.UserCode).HasColumnName("Student_Code").HasMaxLength(50);
            entity.HasIndex(u => u.UserCode).IsUnique(); 
            entity.Property(u => u.UserName).HasColumnName("User_Name").HasMaxLength(50);
            entity.HasIndex(u => u.UserName).IsUnique();

            entity.Property(u => u.HashPassword).HasColumnName("Hash_Password").IsRequired();

            entity.Property(u => u.Role).HasColumnName("Role").HasConversion<string>().HasMaxLength(20).HasDefaultValue(UserRole.Student);
            entity.Property(u => u.CreatedAt).HasColumnName("Created_At");
            entity.Property(u => u.UpdatedAt).HasColumnName("Updated_At");

            entity.Property(u => u.Status)
                  .HasColumnName("Status")
                  .HasConversion<string>()
                  .HasMaxLength(20);
        });
        modelBuilder.Entity<User>().HasData(UserSeedData.GetSeedUsers());

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("RefreshTokens");
            entity.HasKey(rt => rt.Id);

            entity.Property(rt => rt.Token).IsRequired().HasMaxLength(500);
            entity.HasIndex(rt => rt.Token).IsUnique();

            entity.HasOne(rt => rt.User)
                  .WithMany()
                  .HasForeignKey(rt => rt.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
