using MyArchitecture.Application.Projects;

namespace MyArchitecture.Api.Endpoints;

internal static class ProjectEndpoints
{
    private sealed record SpeechRequest(string? Text);

    public static void MapProjects(this IEndpointRouteBuilder app)
    {
        var projects = app.MapGroup("/api/projects");
        projects.MapPost("/", async (SpeechRequest request, HttpContext http, ProjectService service, CancellationToken ct) => Respond(await service.CreateAsync(request.Text, http.Author(), ct)));
        projects.MapPost("/{id:guid}/refine", async (Guid id, SpeechRequest request, HttpContext http, ProjectService service, CancellationToken ct) => Respond(await service.RefineAsync(id, request.Text, http.Visitor(), ct)));
        projects.MapPost("/{id:guid}/copy", async (Guid id, HttpContext http, ProjectService service, CancellationToken ct) => Respond(await service.CopyAsync(id, http.Author(), ct)));
        projects.MapGet("/{id:guid}", async (Guid id, HttpContext http, ProjectService service, CancellationToken ct) => Respond(await service.GetAsync(id, http.Visitor(), ct)));
        projects.MapGet("/", async (HttpContext http, ProjectService service, CancellationToken ct) => Results.Ok(await service.ListAsync(http.Visitor().UserId!.Value, ct))).RequireAuthorization();
        projects.MapDelete("/{id:guid}", async (Guid id, HttpContext http, ProjectService service, CancellationToken ct) =>
            await service.DeleteAsync(id, http.Visitor(), ct) is { } error ? Problem(error) : Results.NoContent()).RequireAuthorization();
    }

    private static IResult Respond(Outcome outcome) => outcome.Error is { } error ? Problem(error) : Results.Ok(outcome.Value);

    private static IResult Problem(ProjectError error) => error switch
    {
        ProjectError.EmptyText => Results.Problem("Фраза пустая. Скажите или напишите, какой дом или квартира нужны.", statusCode: 400),
        ProjectError.NotUnderstood => Results.Problem("В этой фразе нет размеров или пожеланий. Скажите, например: «6 соток, два этажа, терраса и гараж» или «квартира 80 квадратов, пятый этаж».", statusCode: 422),
        ProjectError.NotYours => Results.Problem("Этот проект создал другой человек. Сохраните себе копию и меняйте её.", statusCode: 403),
        _ => Results.Problem("Такого проекта нет. Возможно, ссылка неполная или проект удалён.", statusCode: 404)
    };
}
