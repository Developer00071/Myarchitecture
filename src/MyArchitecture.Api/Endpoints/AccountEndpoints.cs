using Microsoft.AspNetCore.Authentication;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Application.Accounts;
using MyArchitecture.Domain.Accounts;

namespace MyArchitecture.Api.Endpoints;

internal static class AccountEndpoints
{
    public const string LoginLimit = "login";

    private sealed record RegisterRequest(string? Name, string? Email, string? Password);
    private sealed record LoginRequest(string? Email, string? Password);
    private sealed record PasswordRequest(string? Current, string? Next);
    private sealed record RoleRequest(UserRole Role);
    private sealed record BlockRequest(bool Blocked);
    private sealed record Account(Guid Id, string Name, string Email, bool IsAdmin)
    {
        public static Account Of(User user) => new(user.Id, user.Name, user.Email, user.Role == UserRole.Admin);
    }
    /// <param name="IsFirst">Ещё никто не зарегистрирован: следующий станет администратором.</param>
    private sealed record AccountState(Account? User, bool IsFirst);

    public static void MapAccounts(this IEndpointRouteBuilder app)
    {
        var account = app.MapGroup("/api/account");
        account.MapGet("/", async (HttpContext http, IUserRepository users, CancellationToken ct) =>
        {
            var user = http.Visitor().UserId is { } id ? await users.FindAsync(id, ct) : null;
            return new AccountState(user is null ? null : Account.Of(user), user is null && !await users.AnyAsync(ct));
        });
        account.MapPost("/register", async (RegisterRequest r, HttpContext http, AccountService service, CancellationToken ct) =>
            await EnterAsync(http, await service.RegisterAsync(r.Email, r.Name, r.Password, http.GuestId(), ct))).RequireRateLimiting(LoginLimit);
        account.MapPost("/login", async (LoginRequest r, HttpContext http, AccountService service, CancellationToken ct) =>
            await EnterAsync(http, await service.LoginAsync(r.Email, r.Password, http.GuestId(), ct))).RequireRateLimiting(LoginLimit);
        account.MapPost("/password", async (PasswordRequest r, HttpContext http, AccountService service, CancellationToken ct) =>
            await EnterAsync(http, await service.ChangePasswordAsync(http.Visitor().UserId!.Value, r.Current, r.Next, ct))).RequireAuthorization().RequireRateLimiting(LoginLimit);
        account.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync();
            return Results.NoContent();
        });
    }

    public static void MapAdmin(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin").RequireAuthorization(Session.AdminPolicy);
        admin.MapGet("/", async (AdminService service, CancellationToken ct) => await service.OverviewAsync(ct));
        admin.MapPost("/users/{id:guid}/blocked", async (Guid id, BlockRequest r, HttpContext http, AdminService service, CancellationToken ct) =>
            Done(await service.SetBlockedAsync(http.Visitor().UserId!.Value, id, r.Blocked, ct)));
        admin.MapPost("/users/{id:guid}/role", async (Guid id, RoleRequest r, HttpContext http, AdminService service, CancellationToken ct) =>
            Done(await service.SetRoleAsync(http.Visitor().UserId!.Value, id, r.Role, ct)));
        admin.MapPost("/users/{id:guid}/password", async (Guid id, HttpContext http, AdminService service, CancellationToken ct) =>
        {
            var (outcome, password) = await service.ResetPasswordAsync(http.Visitor().UserId!.Value, id, ct);
            return outcome.Error is { } error ? Problem(error) : Results.Ok(new { password });
        });
    }

    private static async Task<IResult> EnterAsync(HttpContext http, AccountOutcome outcome)
    {
        if (outcome.User is not { } user) return Problem(outcome.Error!.Value);
        await http.SignInAsync(user);
        return Results.Ok(Account.Of(user));
    }

    private static IResult Done(AccountOutcome outcome) => outcome.Error is { } error ? Problem(error) : Results.NoContent();

    private static IResult Problem(AccountError error) => error switch
    {
        AccountError.BadEmail => Results.Problem("Проверьте почту: нужен адрес вида имя@сайт.com.", statusCode: 400),
        AccountError.BadName => Results.Problem("Напишите имя, не длиннее 80 букв.", statusCode: 400),
        AccountError.WeakPassword => Results.Problem($"Пароль короткий: нужно хотя бы {AccountService.MinPasswordLength} символов.", statusCode: 400),
        AccountError.EmailTaken => Results.Problem("Эта почта уже зарегистрирована. Войдите с ней или укажите другую.", statusCode: 409),
        AccountError.WrongCredentials => Results.Problem("Почта или пароль не подходят.", statusCode: 400),
        AccountError.WrongPassword => Results.Problem("Текущий пароль не подходит.", statusCode: 400),
        AccountError.Blocked => Results.Problem("Администратор закрыл доступ к этой учётной записи.", statusCode: 403),
        AccountError.OwnAccount => Results.Problem("Свою учётную запись здесь изменить нельзя.", statusCode: 400),
        _ => Results.Problem("Такого пользователя нет.", statusCode: 404)
    };
}
