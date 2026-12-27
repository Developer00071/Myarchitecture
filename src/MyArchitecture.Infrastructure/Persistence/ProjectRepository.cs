using System.Text.Json;
using System.Text.Json.Serialization;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Projects;

namespace MyArchitecture.Infrastructure.Persistence;

public sealed class ProjectRepository(ProjectsDbContext db) : IProjectRepository
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public async Task<HouseProject?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Projects.FindAsync([id], cancellationToken) is { } record
            ? JsonSerializer.Deserialize<HouseProject>(record.Document, Json)
            : null;

    public async Task SaveAsync(HouseProject project, CancellationToken cancellationToken)
    {
        var document = JsonSerializer.Serialize(project, Json);
        if (await db.Projects.FindAsync([project.Id], cancellationToken) is { } record)
        {
            record.Title = project.Title;
            record.UpdatedAt = project.UpdatedAt;
            record.Document = document;
        }
        else db.Projects.Add(new ProjectRecord { Id = project.Id, Title = project.Title, UpdatedAt = project.UpdatedAt, Document = document });
        await db.SaveChangesAsync(cancellationToken);
    }
}
