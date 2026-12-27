using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Buildings;
using MyArchitecture.Domain.Projects;

namespace MyArchitecture.Application.Projects;

/// <summary>Проект вместе с текстом, который сайт произносит вслух.</summary>
public sealed record ProjectResult(HouseProject Project, string Narration);

public enum ProjectError { EmptyText, NotUnderstood, NotFound }

public sealed record Outcome(ProjectResult? Value, ProjectError? Error)
{
    public static implicit operator Outcome(ProjectError error) => new(null, error);
    public static Outcome Ok(HouseProject project) => new(new ProjectResult(project, Narrator.Describe(project)), null);
}

public sealed class ProjectService(IBriefParser parser, IPriceBookProvider prices, IProjectRepository projects, TimeProvider clock)
{
    public const int MaxTextLength = 2000;

    public async Task<Outcome> CreateAsync(string? text, CancellationToken cancellationToken)
    {
        if (Clean(text) is not { } phrase) return ProjectError.EmptyText;
        if (parser.Parse(phrase) is not { } brief) return ProjectError.NotUnderstood;

        var project = HouseProject.Create(phrase, brief, await prices.GetAsync(cancellationToken), clock.GetUtcNow());
        await projects.SaveAsync(project, cancellationToken);
        return Outcome.Ok(project);
    }

    public async Task<Outcome> RefineAsync(Guid id, string? text, CancellationToken cancellationToken)
    {
        if (Clean(text) is not { } phrase) return ProjectError.EmptyText;
        if (await projects.FindAsync(id, cancellationToken) is not { } current) return ProjectError.NotFound;
        if (ParseChange(phrase, current) is not { } brief) return ProjectError.NotUnderstood;

        var updated = current.Refine(phrase, brief, await prices.GetAsync(cancellationToken), clock.GetUtcNow());
        await projects.SaveAsync(updated, cancellationToken);
        return Outcome.Ok(updated);
    }

    public async Task<Outcome> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await projects.FindAsync(id, cancellationToken) is { } project ? Outcome.Ok(project) : ProjectError.NotFound;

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
