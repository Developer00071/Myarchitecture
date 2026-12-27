using Microsoft.EntityFrameworkCore;

namespace MyArchitecture.Infrastructure.Persistence;

/// <summary>Проект хранится целиком как документ: он всегда читается и заменяется одним куском.</summary>
public sealed class ProjectRecord
{
    public required Guid Id { get; init; }
    public required string Title { get; set; }
    public required DateTimeOffset UpdatedAt { get; set; }
    public required string Document { get; set; }
}

public sealed class ProjectsDbContext(DbContextOptions<ProjectsDbContext> options) : DbContext(options)
{
    public DbSet<ProjectRecord> Projects => Set<ProjectRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<ProjectRecord>().Property(p => p.Title).HasMaxLength(200);
}
