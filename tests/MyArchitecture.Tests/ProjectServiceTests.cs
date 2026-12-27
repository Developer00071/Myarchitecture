using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MyArchitecture.Application.Projects;
using MyArchitecture.Domain.Briefs;
using MyArchitecture.Infrastructure.Persistence;
using MyArchitecture.Infrastructure.Pricing;
using MyArchitecture.Infrastructure.Speech;

namespace MyArchitecture.Tests;

public sealed class ProjectServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly DbContextOptions<ProjectsDbContext> _options;

    public ProjectServiceTests()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<ProjectsDbContext>().UseSqlite(_connection).Options;
        using var db = new ProjectsDbContext(_options);
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private ProjectService Service() => new(new RussianBriefParser(),
        new JsonPriceBookProvider(Path.Combine(AppContext.BaseDirectory, "Pricing", "prices.json")),
        new ProjectRepository(new ProjectsDbContext(_options)), TimeProvider.System);

    [Fact]
    public async Task Creates_saves_and_refines_a_house()
    {
        var ct = CancellationToken.None;
        var created = (await Service().CreateAsync("6 соток, два этажа, подвал, терраса, гараж, гостиная 40 квадратов", ct)).Value!;
        var loaded = (await Service().GetAsync(created.Project.Id, ct)).Value!;
        Assert.Equal(created.Narration, loaded.Narration);
        Assert.Equal(created.Project.Building.LivingArea, loaded.Project.Building.LivingArea);

        var refined = (await Service().RefineAsync(created.Project.Id, "убери гараж", ct)).Value!.Project;
        Assert.DoesNotContain(Feature.Garage, refined.Brief.Features);
        Assert.Equal(2, refined.Utterances.Count);
        Assert.Equal(6, refined.Brief.LandSotkas);
    }

    [Theory]
    [InlineData("6 соток, два этажа, дом 200 квадратов", 200, 600)]
    [InlineData("квартира 80 квадратов, трёхкомнатная", 100, 450)]
    [InlineData("10 соток, дом 300 квадратов из кирпича, подвал, бассейн, сауна, гараж", 200, 750)]
    public async Task Estimate_is_plausible_per_square_meter(string text, double low, double high)
    {
        var project = (await Service().CreateAsync(text, CancellationToken.None)).Value!.Project;
        Assert.InRange((double)project.Estimate.TotalUsd / project.Building.LivingArea, low, high);
        Assert.Equal(project.Estimate.TotalUsd, project.Estimate.Sections.Sum(s => s.Lines.Sum(l => l.TotalUsd) + s.LaborUsd));
        Assert.All(project.Building.Rooms, r => Assert.True(project.Estimate.RoomCostsUsd[r.Id] > 0));
    }

    [Fact]
    public async Task Reports_errors()
    {
        var ct = CancellationToken.None;
        Assert.Equal(ProjectError.EmptyText, (await Service().CreateAsync("  ", ct)).Error);
        Assert.Equal(ProjectError.NotUnderstood, (await Service().CreateAsync("привет", ct)).Error);
        Assert.Equal(ProjectError.NotFound, (await Service().GetAsync(Guid.NewGuid(), ct)).Error);
    }
}
