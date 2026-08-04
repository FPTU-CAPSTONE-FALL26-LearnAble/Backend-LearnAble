using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Data;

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
            entity.HasKey(u => u.Id);
            entity.Property(u => u.FullName).IsRequired().HasMaxLength(200);
            entity.Property(u => u.Email).IsRequired().HasMaxLength(256);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Role).IsRequired().HasMaxLength(50);

            entity.HasQueryFilter(u => !u.IsDeleted);
        });
    }
}
