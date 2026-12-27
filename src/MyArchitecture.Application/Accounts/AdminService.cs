using System.Security.Cryptography;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Accounts;

namespace MyArchitecture.Application.Accounts;

public sealed record AdminUser(Guid Id, string Name, string Email, UserRole Role, bool IsBlocked, DateTimeOffset CreatedAt, int Projects);
public sealed record AdminProject(Guid Id, string Title, DateTimeOffset UpdatedAt, string? Owner);
public sealed record AdminOverview(int ProjectsThisWeek, IReadOnlyList<AdminUser> Users, IReadOnlyList<AdminProject> Projects);

/// <summary>Что видит и может администратор. Себя он не меняет, поэтому хотя бы один администратор остаётся всегда.</summary>
public sealed class AdminService(IUserRepository users, IProjectRepository projects, IPasswordHasher passwords, TimeProvider clock)
{
    public async Task<AdminOverview> OverviewAsync(CancellationToken cancellationToken)
    {
        var people = await users.ListAsync(cancellationToken);
        var all = await projects.ListAsync(null, cancellationToken);
        var names = people.ToDictionary(u => u.Id, u => u.Name);
        var counts = all.Where(p => p.OwnerId is not null).CountBy(p => p.OwnerId!.Value).ToDictionary();
        var weekAgo = clock.GetUtcNow().AddDays(-7);
        return new AdminOverview(
            all.Count(p => p.UpdatedAt >= weekAgo),
            [.. people.Select(u => new AdminUser(u.Id, u.Name, u.Email, u.Role, u.IsBlocked, u.CreatedAt, counts.GetValueOrDefault(u.Id)))],
            [.. all.Select(p => new AdminProject(p.Id, p.Title, p.UpdatedAt, p.OwnerId is { } owner ? names.GetValueOrDefault(owner) : null))]);
    }

    public Task<AccountOutcome> SetBlockedAsync(Guid adminId, Guid userId, bool blocked, CancellationToken cancellationToken) =>
        ChangeAsync(adminId, userId, u => u with { IsBlocked = blocked }, cancellationToken);

    public Task<AccountOutcome> SetRoleAsync(Guid adminId, Guid userId, UserRole role, CancellationToken cancellationToken) =>
        ChangeAsync(adminId, userId, u => u with { Role = role }, cancellationToken);

    /// <summary>Выдаёт временный пароль; прежние сеансы человека закрываются.</summary>
    public async Task<(AccountOutcome Outcome, string? Password)> ResetPasswordAsync(Guid adminId, Guid userId, CancellationToken cancellationToken)
    {
        var password = RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 12);
        var outcome = await ChangeAsync(adminId, userId, u => u with { PasswordHash = passwords.Hash(password), Stamp = Guid.NewGuid() }, cancellationToken);
        return (outcome, outcome.Error is null ? password : null);
    }

    private async Task<AccountOutcome> ChangeAsync(Guid adminId, Guid userId, Func<User, User> change, CancellationToken cancellationToken)
    {
        if (adminId == userId) return AccountError.OwnAccount;
        if (await users.FindAsync(userId, cancellationToken) is not { } user) return AccountError.NotFound;
        var updated = change(user);
        await users.UpdateAsync(updated, cancellationToken);
        return updated;
    }
}
