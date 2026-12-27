using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Application.Projects;
using MyArchitecture.Domain.Accounts;

namespace MyArchitecture.Api.Endpoints;

/// <summary>Сеанс в защищённой cookie и метка гостя, по которой его проекты достанутся ему после входа.</summary>
internal static class Session
{
    public const string AdminPolicy = "admin";
    private const string GuestCookie = "guest";
    private const string StampClaim = "stamp";

    public static void AddSessions(this IServiceCollection services)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = true;
            options.Events.OnRedirectToLogin = context => Fail(context.HttpContext, 401, "Войдите, чтобы продолжить.");
            options.Events.OnRedirectToAccessDenied = context => Fail(context.HttpContext, 403, "Это доступно только администратору.");
            options.Events.OnValidatePrincipal = async context =>
            {
                // Блокировка, смена роли и пароля действуют сразу, а не когда истечёт cookie.
                var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                var user = UserId(context.Principal!) is { } id ? await users.FindAsync(id, context.HttpContext.RequestAborted) : null;
                if (user is null || user.IsBlocked || context.Principal!.FindFirstValue(StampClaim) != user.Stamp.ToString())
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync();
                }
                else context.ReplacePrincipal(PrincipalFor(user));
            };
        });
        services.AddAuthorizationBuilder().AddPolicy(AdminPolicy, policy => policy.RequireRole(nameof(UserRole.Admin)));
    }

    public static Task SignInAsync(this HttpContext http, User user) =>
        http.SignInAsync(PrincipalFor(user), new AuthenticationProperties { IsPersistent = true });

    public static Guid? UserId(ClaimsPrincipal principal) => Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public static Guid? GuestId(this HttpContext http) => Guid.TryParse(http.Request.Cookies[GuestCookie], out var id) ? id : null;

    public static Visitor Visitor(this HttpContext http) => new(UserId(http.User), http.GuestId(), http.User.IsInRole(nameof(UserRole.Admin)));

    /// <summary>То же, но гостю без метки выдаёт её: сейчас он создаст свой проект.</summary>
    public static Visitor Author(this HttpContext http)
    {
        var visitor = http.Visitor();
        if (visitor.UserId is not null || visitor.GuestId is not null) return visitor;
        var guest = Guid.NewGuid();
        http.Response.Cookies.Append(GuestCookie, guest.ToString(), new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = http.Request.IsHttps, MaxAge = TimeSpan.FromDays(365), IsEssential = true
        });
        return visitor with { GuestId = guest };
    }

    public static Task Fail(HttpContext http, int status, string message) => Results.Problem(message, statusCode: status).ExecuteAsync(http);

    private static ClaimsPrincipal PrincipalFor(User user) => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role.ToString()), new Claim(StampClaim, user.Stamp.ToString())
    ], CookieAuthenticationDefaults.AuthenticationScheme));
}
