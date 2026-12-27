using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MyArchitecture.Application.Accounts;
using MyArchitecture.Application.Projects;
using MyArchitecture.Domain.Accounts;
using MyArchitecture.Infrastructure.Accounts;
using MyArchitecture.Infrastructure.Persistence;
using MyArchitecture.Infrastructure.Pricing;
using MyArchitecture.Infrastructure.Speech;

namespace MyArchitecture.Tests;

public sealed class AccountTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly DbContextOptions<ProjectsDbContext> _options;

    public AccountTests()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<ProjectsDbContext>().UseSqlite(_connection).Options;
        DatabaseSetup.PrepareAsync(Db()).GetAwaiter().GetResult();
    }

    public void Dispose() => _connection.Dispose();

    private ProjectsDbContext Db() => new(_options);
    private AccountService Accounts() => new(new UserRepository(Db()), new ProjectRepository(Db()), new PasswordHasher(), TimeProvider.System);
    private AdminService Admins() => new(new UserRepository(Db()), new ProjectRepository(Db()), new PasswordHasher(), TimeProvider.System);
    private ProjectService Projects() => new(new RussianBriefParser(), new JsonPriceBookProvider(Path.Combine(AppContext.BaseDirectory, "Pricing", "prices.json")), new ProjectRepository(Db()), TimeProvider.System);

    [Fact]
    public async Task First_user_becomes_admin_and_the_next_does_not()
    {
        var first = (await Accounts().RegisterAsync(" First@Example.com ", "Первый", "test-pass-1", null, Ct)).User!;
        var second = (await Accounts().RegisterAsync("second@example.com", "Второй", "test-pass-2", null, Ct)).User!;
        Assert.Equal(("first@example.com", UserRole.Admin), (first.Email, first.Role));
        Assert.Equal(UserRole.User, second.Role);
        Assert.DoesNotContain("test-pass-1", first.PasswordHash);
        Assert.Equal(first.Id, (await Accounts().LoginAsync("FIRST@example.com", "test-pass-1", null, Ct)).User!.Id);
    }

    [Theory]
    [InlineData("нет", "Имя", "test-pass-1", AccountError.BadEmail)]
    [InlineData("a@b", "Имя", "test-pass-1", AccountError.BadEmail)]
    [InlineData("Имя <a@b.com>", "Имя", "test-pass-1", AccountError.BadEmail)]
    [InlineData("a@b.com", "  ", "test-pass-1", AccountError.BadName)]
    [InlineData("a@b.com", "Имя", "short", AccountError.WeakPassword)]
    [InlineData("TAKEN@example.com", "Имя", "test-pass-1", AccountError.EmailTaken)]
    public async Task Rejects_bad_registration(string email, string name, string password, AccountError error)
    {
        await Accounts().RegisterAsync("taken@example.com", "Занято", "test-pass-1", null, Ct);
        Assert.Equal(error, (await Accounts().RegisterAsync(email, name, password, null, Ct)).Error);
    }

    [Fact]
    public async Task Seeder_creates_admin_and_client_once()
    {
        AccountSeeder Seeder() => new(new UserRepository(Db()), new PasswordHasher(), TimeProvider.System);
        SeedUser[] seeds = [new("Клиент", "Client@example.com", "test-pass-1"), new("Админ", "admin@example.com", "test-pass-2", UserRole.Admin)];
        Assert.Equal(["admin@example.com", "client@example.com"], await Seeder().SeedAsync(seeds, Ct));
        Assert.Equal(UserRole.Admin, (await Accounts().LoginAsync("admin@example.com", "test-pass-2", null, Ct)).User!.Role);
        var client = (await Accounts().LoginAsync("client@example.com", "test-pass-1", null, Ct)).User!;
        Assert.Equal(UserRole.User, client.Role);

        // Повторный запуск не возвращает старый пароль.
        await Accounts().ChangePasswordAsync(client.Id, "test-pass-1", "test-pass-3", Ct);
        Assert.Empty(await Seeder().SeedAsync(seeds, Ct));
        Assert.Null((await Accounts().LoginAsync("client@example.com", "test-pass-3", null, Ct)).Error);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Seeder().SeedAsync([new("Имя", "new@example.com", "")], Ct));
    }

    [Fact]
    public async Task Guest_projects_move_to_the_account()
    {
        var guest = Guid.NewGuid();
        var mine = (await Projects().CreateAsync("6 соток, два этажа", new Visitor(null, guest), Ct)).Value!.Project;
        await Projects().CreateAsync("8 соток", new Visitor(null, Guid.NewGuid()), Ct);
        var user = (await Accounts().RegisterAsync("a@example.com", "Имя", "test-pass-1", guest, Ct)).User!;
        Assert.Equal(mine.Id, Assert.Single(await Projects().ListAsync(user.Id, Ct)).Id);
        // Следующий вошедший в этом же браузере чужих проектов не получает.
        var other = (await Accounts().RegisterAsync("b@example.com", "Имя", "test-pass-1", guest, Ct)).User!;
        Assert.Empty(await Projects().ListAsync(other.Id, Ct));
        Assert.False((await Projects().GetAsync(mine.Id, new Visitor(other.Id, guest), Ct)).Value!.CanEdit);
    }

    [Fact]
    public async Task Admin_blocks_promotes_and_resets_password()
    {
        var admin = (await Accounts().RegisterAsync("admin@example.com", "Админ", "test-pass-1", null, Ct)).User!;
        var user = (await Accounts().RegisterAsync("user@example.com", "Имя", "test-pass-2", null, Ct)).User!;

        await Admins().SetBlockedAsync(admin.Id, user.Id, true, Ct);
        Assert.Equal(AccountError.Blocked, (await Accounts().LoginAsync(user.Email, "test-pass-2", null, Ct)).Error);
        Assert.Equal(AccountError.WrongCredentials, (await Accounts().LoginAsync(user.Email, "wrong-pass", null, Ct)).Error);
        await Admins().SetBlockedAsync(admin.Id, user.Id, false, Ct);

        var (_, password) = await Admins().ResetPasswordAsync(admin.Id, user.Id, Ct);
        var entered = (await Accounts().LoginAsync(user.Email, password, null, Ct)).User!;
        Assert.NotEqual(user.Stamp, entered.Stamp);
        Assert.Equal(AccountError.WrongPassword, (await Accounts().ChangePasswordAsync(user.Id, "test-pass-2", "test-pass-3", Ct)).Error);
        Assert.Null((await Accounts().ChangePasswordAsync(user.Id, password, "test-pass-3", Ct)).Error);

        Assert.Equal(AccountError.OwnAccount, (await Admins().SetRoleAsync(admin.Id, admin.Id, UserRole.User, Ct)).Error);
        await Admins().SetRoleAsync(admin.Id, user.Id, UserRole.Admin, Ct);
        await Projects().CreateAsync("6 соток", new Visitor(user.Id, null), Ct);
        var overview = await Admins().OverviewAsync(Ct);
        Assert.Equal((1, UserRole.Admin), (overview.Users.Single(u => u.Id == user.Id).Projects, overview.Users.Single(u => u.Id == user.Id).Role));
        Assert.Equal((1, "Имя"), (overview.ProjectsThisWeek, overview.Projects.Single().Owner));
    }

    [Fact]
    public async Task Old_database_is_upgraded_without_losing_projects()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var db = new ProjectsDbContext(new DbContextOptionsBuilder<ProjectsDbContext>().UseSqlite(connection).Options);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE "Projects" ("Id" TEXT NOT NULL CONSTRAINT "PK_Projects" PRIMARY KEY, "Title" TEXT NOT NULL, "UpdatedAt" TEXT NOT NULL, "Document" TEXT NOT NULL);
            INSERT INTO "Projects" VALUES ('0A000000-0000-0000-0000-000000000001', 'Дом', '2026-12-27 07:46:04+00:00', '');
            """);
        await DatabaseSetup.PrepareAsync(db);
        await DatabaseSetup.PrepareAsync(db);
        Assert.Equal("Дом", Assert.Single(await new ProjectRepository(db).ListAsync(null, Ct)).Title);
        Assert.Equal(UserRole.Admin, (await new UserRepository(db).AddAsync(new User { Id = Guid.NewGuid(), Email = "a@b.com", Name = "Имя", PasswordHash = "", Stamp = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow }, Ct))!.Role);
    }
}
