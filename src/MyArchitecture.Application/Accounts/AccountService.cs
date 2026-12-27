using System.Net.Mail;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Accounts;

namespace MyArchitecture.Application.Accounts;

public enum AccountError { BadEmail, BadName, WeakPassword, EmailTaken, WrongCredentials, WrongPassword, Blocked, NotFound, OwnAccount }

public sealed record AccountOutcome(User? User, AccountError? Error)
{
    public static implicit operator AccountOutcome(AccountError error) => new(null, error);
    public static implicit operator AccountOutcome(User user) => new(user, null);
}

public sealed class AccountService(IUserRepository users, IProjectRepository projects, IPasswordHasher passwords, TimeProvider clock)
{
    public const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 128;

    public async Task<AccountOutcome> RegisterAsync(string? email, string? name, string? password, Guid? guestId, CancellationToken cancellationToken)
    {
        if (NormalizeEmail(email) is not { } address) return AccountError.BadEmail;
        if (name?.Trim() is not { Length: > 0 and <= 80 } display) return AccountError.BadName;
        if (!IsStrong(password)) return AccountError.WeakPassword;

        var user = await users.AddAsync(new User
        {
            Id = Guid.NewGuid(), Email = address, Name = display, PasswordHash = passwords.Hash(password!), Stamp = Guid.NewGuid(), CreatedAt = clock.GetUtcNow()
        }, cancellationToken);
        if (user is null) return AccountError.EmailTaken;
        if (guestId is { } guest) await projects.ClaimAsync(guest, user.Id, cancellationToken);
        return user;
    }

    public async Task<AccountOutcome> LoginAsync(string? email, string? password, Guid? guestId, CancellationToken cancellationToken)
    {
        var user = NormalizeEmail(email) is { } address ? await users.FindByEmailAsync(address, cancellationToken) : null;
        if (password is not { Length: > 0 and <= MaxPasswordLength }) return AccountError.WrongCredentials;
        if (user is null)
        {
            // Тратим столько же времени, чтобы по скорости ответа нельзя было узнать, есть ли такая почта.
            passwords.Hash(password);
            return AccountError.WrongCredentials;
        }
        if (!passwords.Verify(user.PasswordHash, password)) return AccountError.WrongCredentials;
        if (user.IsBlocked) return AccountError.Blocked;
        if (guestId is { } guest) await projects.ClaimAsync(guest, user.Id, cancellationToken);
        return user;
    }

    public async Task<AccountOutcome> ChangePasswordAsync(Guid id, string? current, string? next, CancellationToken cancellationToken)
    {
        if (await users.FindAsync(id, cancellationToken) is not { } user) return AccountError.NotFound;
        if (current is not { Length: > 0 and <= MaxPasswordLength } || !passwords.Verify(user.PasswordHash, current)) return AccountError.WrongPassword;
        if (!IsStrong(next)) return AccountError.WeakPassword;
        var updated = user with { PasswordHash = passwords.Hash(next!), Stamp = Guid.NewGuid() };
        await users.UpdateAsync(updated, cancellationToken);
        return updated;
    }

    internal static bool IsStrong(string? password) => password is { Length: >= MinPasswordLength and <= MaxPasswordLength };

    internal static string? NormalizeEmail(string? email)
    {
        var trimmed = email?.Trim().ToLowerInvariant();
        return trimmed is { Length: > 0 and <= 200 } && MailAddress.TryCreate(trimmed, out var parsed) && parsed.Address == trimmed && parsed.Host.Contains('.') ? trimmed : null;
    }
}
