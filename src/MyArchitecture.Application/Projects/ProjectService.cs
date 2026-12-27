using MyArchitecture.Application.Abstractions;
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
        if (parser.Parse(phrase, current.Brief) is not { } brief) return ProjectError.NotUnderstood;

        var updated = current.Refine(phrase, brief, await prices.GetAsync(cancellationToken), clock.GetUtcNow());
        await projects.SaveAsync(updated, cancellationToken);
        return Outcome.Ok(updated);
    }

    public async Task<Outcome> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await projects.FindAsync(id, cancellationToken) is { } project ? Outcome.Ok(project) : ProjectError.NotFound;

    private static string? Clean(string? text)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length > MaxTextLength ? trimmed[..MaxTextLength] : trimmed;
    }
}
