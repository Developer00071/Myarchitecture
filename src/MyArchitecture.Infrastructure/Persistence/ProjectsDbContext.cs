using Microsoft.EntityFrameworkCore;
using MyArchitecture.Domain.Accounts;

namespace MyArchitecture.Infrastructure.Persistence;

/// <summary>Проект хранится целиком как документ: он всегда читается и заменяется одним куском.</summary>
public sealed class ProjectRecord
{
    public required Guid Id { get; init; }
    public required string Title { get; set; }
    public required DateTimeOffset UpdatedAt { get; set; }
    public required string Document { get; set; }
    public Guid? OwnerId { get; set; }
    public Guid? GuestId { get; set; }
}

public sealed class ProjectsDbContext(DbContextOptions<ProjectsDbContext> options) : DbContext(options)
{
    public DbSet<ProjectRecord> Projects => Set<ProjectRecord>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProjectRecord>(project =>
        {
            project.Property(p => p.Title).HasMaxLength(200);
            project.HasIndex(p => p.OwnerId);
            project.HasIndex(p => p.GuestId);
        });
        modelBuilder.Entity<User>(user =>
        {
            user.HasIndex(u => u.Email).IsUnique();
            user.Property(u => u.Role).HasConversion<string>();
        });
    }
}
