using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Accounts;

namespace MyArchitecture.Application.Accounts;

public sealed record SeedUser(string? Name, string? Email, string? Password, UserRole Role = UserRole.User);

/// <summary>Заводит при запуске учётные записи из файла настроек. Уже существующие не меняет: человек мог сменить пароль.</summary>
public sealed class AccountSeeder(IUserRepository users, IPasswordHasher passwords, TimeProvider clock)
{
    /// <returns>Почты созданных записей.</returns>
    public async Task<IReadOnlyList<string>> SeedAsync(IEnumerable<SeedUser> seeds, CancellationToken cancellationToken)
    {
        var created = new List<string>();
        // Администратор первым: иначе в пустой базе им стал бы тот, кто раньше в списке.
        foreach (var seed in seeds.OrderByDescending(s => s.Role == UserRole.Admin))
        {
            if (AccountService.NormalizeEmail(seed.Email) is not { } email || seed.Name?.Trim() is not { Length: > 0 and <= 80 } name || !AccountService.IsStrong(seed.Password))
                throw new InvalidOperationException($"Начальная учётная запись «{seed.Email}» заполнена неверно: нужны имя, почта и пароль не короче {AccountService.MinPasswordLength} символов.");
            if (await users.FindByEmailAsync(email, cancellationToken) is not null) continue;
            var added = await users.AddAsync(new User
            {
                Id = Guid.NewGuid(), Email = email, Name = name, PasswordHash = passwords.Hash(seed.Password!), Role = seed.Role, Stamp = Guid.NewGuid(), CreatedAt = clock.GetUtcNow()
            }, cancellationToken);
            if (added is not null) created.Add(email);
        }
        return created;
    }
}
