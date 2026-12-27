using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Projects;

namespace MyArchitecture.Infrastructure.Persistence;

public sealed class ProjectRepository(ProjectsDbContext db) : IProjectRepository
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public async Task<StoredProject?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Projects.FindAsync([id], cancellationToken) is { } record
            ? new StoredProject(JsonSerializer.Deserialize<HouseProject>(record.Document, Json)!, record.OwnerId, record.GuestId)
            : null;

    public async Task SaveAsync(StoredProject stored, CancellationToken cancellationToken)
    {
        var project = stored.Project;
        var document = JsonSerializer.Serialize(project, Json);
        if (await db.Projects.FindAsync([project.Id], cancellationToken) is { } record)
        {
            record.Title = project.Title;
            record.UpdatedAt = project.UpdatedAt;
            record.Document = document;
        }
        else
            db.Projects.Add(new ProjectRecord
            {
                Id = project.Id, Title = project.Title, UpdatedAt = project.UpdatedAt, Document = document, OwnerId = stored.OwnerId, GuestId = stored.GuestId
            });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProjectSummary>> ListAsync(Guid? ownerId, CancellationToken cancellationToken)
    {
        var rows = await db.Projects.Where(p => ownerId == null || p.OwnerId == ownerId)
            .Select(p => new ProjectSummary(p.Id, p.Title, p.UpdatedAt, p.OwnerId)).ToListAsync(cancellationToken);
        return [.. rows.OrderByDescending(p => p.UpdatedAt)];
    }

    public Task ClaimAsync(Guid guestId, Guid userId, CancellationToken cancellationToken) =>
        db.Projects.Where(p => p.GuestId == guestId && p.OwnerId == null)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.OwnerId, (Guid?)userId).SetProperty(p => p.GuestId, (Guid?)null), cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) => db.Projects.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken);
}
