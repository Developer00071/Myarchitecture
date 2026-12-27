using System.Text.Json.Serialization;
using MyArchitecture.Application.Projects;
using MyArchitecture.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMyArchitecture(builder.Configuration.GetConnectionString("Projects") ?? "Data Source=myarchitecture.db");
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();
await app.Services.PrepareDatabaseAsync();

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();

var projects = app.MapGroup("/api/projects");
projects.MapPost("/", async (SpeechRequest request, ProjectService service, CancellationToken ct) => Respond(await service.CreateAsync(request.Text, ct)));
projects.MapPost("/{id:guid}/refine", async (Guid id, SpeechRequest request, ProjectService service, CancellationToken ct) => Respond(await service.RefineAsync(id, request.Text, ct)));
projects.MapGet("/{id:guid}", async (Guid id, ProjectService service, CancellationToken ct) => Respond(await service.GetAsync(id, ct)));

app.Map("/api/{**rest}", () => Results.NotFound());
app.MapFallbackToFile("index.html");
app.Run();

static IResult Respond(Outcome outcome) => outcome.Error switch
{
    null => Results.Ok(outcome.Value),
    ProjectError.EmptyText => Results.Problem("Фраза пустая. Скажите или напишите, какой дом или квартира нужны.", statusCode: 400),
    ProjectError.NotUnderstood => Results.Problem("В этой фразе нет размеров или пожеланий. Скажите, например: «6 соток, два этажа, терраса и гараж» или «квартира 80 квадратов, пятый этаж».", statusCode: 422),
    _ => Results.Problem("Такого проекта нет. Возможно, ссылка неполная.", statusCode: 404)
};

internal sealed record SpeechRequest(string? Text);
