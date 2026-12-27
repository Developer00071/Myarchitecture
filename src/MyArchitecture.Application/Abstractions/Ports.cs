using MyArchitecture.Domain.Accounts;
using MyArchitecture.Domain.Briefs;
using MyArchitecture.Domain.Estimating;
using MyArchitecture.Domain.Projects;

namespace MyArchitecture.Application.Abstractions;

public interface IBriefParser
{
    /// <summary>Разбирает речь. Если передан прежний бриф, фраза считается правкой к нему.</summary>
    /// <returns>null, если во фразе не нашлось ничего про дом или квартиру.</returns>
    DesignBrief? Parse(string text, DesignBrief? previous = null);
}

/// <summary>Проект и тот, кому он принадлежит. Гость — браузер без входа; у старых проектов нет ни того ни другого.</summary>
public sealed record StoredProject(HouseProject Project, Guid? OwnerId, Guid? GuestId);

public sealed record ProjectSummary(Guid Id, string Title, DateTimeOffset UpdatedAt, Guid? OwnerId);

public interface IProjectRepository
{
    Task<StoredProject?> FindAsync(Guid id, CancellationToken cancellationToken);
    /// <summary>Владелец записывается один раз, при создании проекта.</summary>
    Task SaveAsync(StoredProject stored, CancellationToken cancellationToken);
    /// <summary>Новые первыми; ownerId = null — проекты всех.</summary>
    Task<IReadOnlyList<ProjectSummary>> ListAsync(Guid? ownerId, CancellationToken cancellationToken);
    /// <summary>Передаёт пользователю всё, что он построил в этом браузере до входа.</summary>
    Task ClaimAsync(Guid guestId, Guid userId, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface IUserRepository
{
    Task<User?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken);
    Task<bool> AnyAsync(CancellationToken cancellationToken);
    /// <summary>Добавляет пользователя; самый первый становится администратором.</summary>
    /// <returns>null, если почта уже занята.</returns>
    Task<User?> AddAsync(User user, CancellationToken cancellationToken);
    Task UpdateAsync(User user, CancellationToken cancellationToken);
    /// <summary>Новые первыми.</summary>
    Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public interface IPriceBookProvider
{
    Task<PriceBook> GetAsync(CancellationToken cancellationToken);
}
