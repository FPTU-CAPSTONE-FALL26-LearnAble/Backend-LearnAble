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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");

            entity.HasKey(u => u.UserId);
            entity.Property(u => u.UserId).HasColumnName("User_ID");

            entity.Property(u => u.UserName).HasColumnName("User_Name").IsRequired().HasMaxLength(200);
            entity.Property(u => u.Dob).HasColumnName("DOB");
            entity.Property(u => u.Gender).HasColumnName("Gender").HasMaxLength(20);
            entity.Property(u => u.PhoneNumber).HasColumnName("Phone_Number").HasMaxLength(20);
            entity.Property(u => u.Address).HasColumnName("Address").HasMaxLength(500);

            entity.Property(u => u.Email).HasColumnName("Email").IsRequired().HasMaxLength(256);
            entity.HasIndex(u => u.Email).IsUnique(); // Unique key 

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
    }
}
