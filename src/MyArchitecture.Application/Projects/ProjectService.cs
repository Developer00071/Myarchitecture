using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Buildings;
using MyArchitecture.Domain.Projects;

namespace MyArchitecture.Application.Projects;

/// <summary>Проект вместе с текстом, который сайт произносит вслух.</summary>
/// <param name="CanEdit">false — проект чужой: его можно смотреть и скопировать себе.</param>
public sealed record ProjectResult(HouseProject Project, string Narration, bool CanEdit);

/// <summary>Кто пришёл: вошедший пользователь или гость, которого помнит браузер.</summary>
public sealed record Visitor(Guid? UserId, Guid? GuestId, bool IsAdmin = false)
{
    public bool CanEdit(StoredProject stored) => IsAdmin
        || (stored.OwnerId is null && stored.GuestId is null)
        || (stored.OwnerId is { } owner ? owner == UserId : stored.GuestId == GuestId);

    public StoredProject Own(HouseProject project) => new(project, UserId, UserId is null ? GuestId : null);
}

public enum ProjectError { EmptyText, NotUnderstood, NotFound, NotYours }

public sealed record Outcome(ProjectResult? Value, ProjectError? Error)
{
    public static implicit operator Outcome(ProjectError error) => new(null, error);
    public static Outcome Ok(HouseProject project, bool canEdit = true) => new(new ProjectResult(project, Narrator.Describe(project), canEdit), null);
}

public sealed class ProjectService(IBriefParser parser, IPriceBookProvider prices, IProjectRepository projects, TimeProvider clock)
{
    public const int MaxTextLength = 2000;

    public async Task<Outcome> CreateAsync(string? text, Visitor visitor, CancellationToken cancellationToken)
    {
        if (Clean(text) is not { } phrase) return ProjectError.EmptyText;
        if (parser.Parse(phrase) is not { } brief) return ProjectError.NotUnderstood;

        var project = HouseProject.Create(phrase, brief, await prices.GetAsync(cancellationToken), clock.GetUtcNow());
        await projects.SaveAsync(visitor.Own(project), cancellationToken);
        return Outcome.Ok(project);
    }

    public async Task<Outcome> RefineAsync(Guid id, string? text, Visitor visitor, CancellationToken cancellationToken)
    {
        if (Clean(text) is not { } phrase) return ProjectError.EmptyText;
        if (await projects.FindAsync(id, cancellationToken) is not { } stored) return ProjectError.NotFound;
        if (!visitor.CanEdit(stored)) return ProjectError.NotYours;
        var current = stored.Project;
        if (ParseChange(phrase, current) is not { } brief) return ProjectError.NotUnderstood;

        var updated = current.Refine(phrase, brief, await prices.GetAsync(cancellationToken), clock.GetUtcNow());
        await projects.SaveAsync(stored with { Project = updated }, cancellationToken);
        return Outcome.Ok(updated);
    }

    public async Task<Outcome> GetAsync(Guid id, Visitor visitor, CancellationToken cancellationToken) =>
        await projects.FindAsync(id, cancellationToken) is { } stored ? Outcome.Ok(stored.Project, visitor.CanEdit(stored)) : ProjectError.NotFound;

    public async Task<Outcome> CopyAsync(Guid id, Visitor visitor, CancellationToken cancellationToken)
    {
        if (await projects.FindAsync(id, cancellationToken) is not { } stored) return ProjectError.NotFound;
        var now = clock.GetUtcNow();
        var copy = stored.Project with { Id = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now };
        await projects.SaveAsync(visitor.Own(copy), cancellationToken);
        return Outcome.Ok(copy);
    }

    public Task<IReadOnlyList<ProjectSummary>> ListAsync(Guid userId, CancellationToken cancellationToken) => projects.ListAsync(userId, cancellationToken);

    /// <returns>null, если проект удалён.</returns>
    public async Task<ProjectError?> DeleteAsync(Guid id, Visitor visitor, CancellationToken cancellationToken)
    {
        if (await projects.FindAsync(id, cancellationToken) is not { } stored) return ProjectError.NotFound;
        // Старые проекты без владельца открыты для правок всем, но удалить их может только администратор.
        if (!visitor.IsAdmin && (stored.OwnerId is null || stored.OwnerId != visitor.UserId)) return ProjectError.NotYours;
        await projects.DeleteAsync(id, cancellationToken);
        return null;
    }

    /// <summary>«Добавь спальню» считаем от числа спален в построенном доме, даже если человек его не называл.</summary>
    private DesignBrief? ParseChange(string phrase, HouseProject project)
    {
        var before = project.Brief;
        var bedrooms = before.Bedrooms ?? project.Building.Rooms.Count(r => r.Type is RoomType.Bedroom or RoomType.MasterBedroom);
        var bathrooms = before.Bathrooms ?? project.Building.Rooms.Count(r => r.Type is RoomType.Bathroom or RoomType.Ensuite);
        if (parser.Parse(phrase, before with { Bedrooms = bedrooms, Bathrooms = bathrooms }) is not { } after) return null;
        return after with
        {
            Bedrooms = after.Bedrooms == bedrooms ? before.Bedrooms : after.Bedrooms,
            Bathrooms = after.Bathrooms == bathrooms ? before.Bathrooms : after.Bathrooms
        };
    }

    private static string? Clean(string? text)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length > MaxTextLength ? trimmed[..MaxTextLength] : trimmed;
    }
}
