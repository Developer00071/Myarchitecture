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

    private static readonly Visitor Guest = new(null, Guid.NewGuid());

    private ProjectService Service() => new(new RussianBriefParser(),
        new JsonPriceBookProvider(Path.Combine(AppContext.BaseDirectory, "Pricing", "prices.json")),
        new ProjectRepository(new ProjectsDbContext(_options)), TimeProvider.System);

    [Fact]
    public async Task Creates_saves_and_refines_a_house()
    {
        var ct = CancellationToken.None;
        var created = (await Service().CreateAsync("6 соток, два этажа, подвал, терраса, гараж, гостиная 40 квадратов", Guest, ct)).Value!;
        var loaded = (await Service().GetAsync(created.Project.Id, Guest, ct)).Value!;
        Assert.Equal(created.Narration, loaded.Narration);
        Assert.Equal(created.Project.Building.LivingArea, loaded.Project.Building.LivingArea);

        var refined = (await Service().RefineAsync(created.Project.Id, "убери гараж", Guest, ct)).Value!.Project;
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
        var project = (await Service().CreateAsync(text, Guest, CancellationToken.None)).Value!.Project;
        Assert.InRange((double)project.Estimate.TotalUsd / project.Building.LivingArea, low, high);
        Assert.Equal(project.Estimate.TotalUsd, project.Estimate.Sections.Sum(s => s.Lines.Sum(l => l.TotalUsd) + s.LaborUsd));
        Assert.All(project.Building.Rooms, r => Assert.True(project.Estimate.RoomCostsUsd[r.Id] > 0));
    }

    [Fact]
    public async Task Counts_added_bedrooms_from_the_built_house()
    {
        var ct = CancellationToken.None;
        var house = (await Service().CreateAsync("8 соток, два этажа", Guest, ct)).Value!.Project;
        int Bedrooms(MyArchitecture.Domain.Projects.HouseProject p) => p.Building.Rooms.Count(r => r.Type is Domain.Buildings.RoomType.Bedroom or Domain.Buildings.RoomType.MasterBedroom);
        var more = (await Service().RefineAsync(house.Id, "добавь спальню на первый этаж", Guest, ct)).Value!.Project;
        Assert.Equal(Bedrooms(house) + 1, Bedrooms(more));
        Assert.Contains(more.Building.Levels[0].Rooms, r => r.Type == Domain.Buildings.RoomType.Bedroom);
        // Просьба не про спальни не превращает наше решение в требование человека.
        Assert.Null((await Service().RefineAsync(house.Id, "добавь бассейн", Guest, ct)).Value!.Project.Brief.Bathrooms);
    }

    [Fact]
    public async Task Stranger_can_look_and_copy_but_not_change()
    {
        var ct = CancellationToken.None;
        var owner = new Visitor(Guid.NewGuid(), null);
        var stranger = new Visitor(Guid.NewGuid(), Guid.NewGuid());
        var project = (await Service().CreateAsync("6 соток, два этажа", owner, ct)).Value!.Project;

        Assert.False((await Service().GetAsync(project.Id, stranger, ct)).Value!.CanEdit);
        Assert.Equal(ProjectError.NotYours, (await Service().RefineAsync(project.Id, "добавь бассейн", stranger, ct)).Error);
        Assert.Equal(ProjectError.NotYours, await Service().DeleteAsync(project.Id, stranger, ct));

        var copy = (await Service().CopyAsync(project.Id, stranger, ct)).Value!.Project;
        Assert.NotNull((await Service().RefineAsync(copy.Id, "добавь бассейн", stranger, ct)).Value);
        Assert.Equal(copy.Id, Assert.Single(await Service().ListAsync(stranger.UserId!.Value, ct)).Id);

        Assert.True((await Service().GetAsync(project.Id, new Visitor(Guid.NewGuid(), null, IsAdmin: true), ct)).Value!.CanEdit);
        Assert.Null(await Service().DeleteAsync(project.Id, owner, ct));
        Assert.Equal(ProjectError.NotFound, (await Service().GetAsync(project.Id, owner, ct)).Error);
    }

    [Fact]
    public async Task Reports_errors()
    {
        var ct = CancellationToken.None;
        Assert.Equal(ProjectError.EmptyText, (await Service().CreateAsync("  ", Guest, ct)).Error);
        Assert.Equal(ProjectError.NotUnderstood, (await Service().CreateAsync("привет", Guest, ct)).Error);
        Assert.Equal(ProjectError.NotFound, (await Service().GetAsync(Guid.NewGuid(), Guest, ct)).Error);
    }
}
