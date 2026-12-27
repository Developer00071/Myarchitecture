using System.Data;
using Microsoft.EntityFrameworkCore;
using MyArchitecture.Application.Abstractions;
using MyArchitecture.Domain.Accounts;

namespace MyArchitecture.Infrastructure.Persistence;

public sealed class UserRepository(ProjectsDbContext db) : IUserRepository
{
    public Task<User?> FindAsync(Guid id, CancellationToken cancellationToken) => db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
    public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken) => db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email, cancellationToken);
    public Task<bool> AnyAsync(CancellationToken cancellationToken) => db.Users.AnyAsync(cancellationToken);

    public async Task<User?> AddAsync(User user, CancellationToken cancellationToken)
    {
        // Запись под блокировкой: двое одновременно не станут «первыми» и не займут одну почту.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (await db.Users.AnyAsync(u => u.Email == user.Email, cancellationToken)) return null;
        var added = user with { Role = await db.Users.AnyAsync(cancellationToken) ? user.Role : UserRole.Admin };
        db.Users.Add(added);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return added;
    }

    public async Task UpdateAsync(User user, CancellationToken cancellationToken)
    {
        db.Users.Update(user);
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    // SQLite не умеет сортировать DateTimeOffset, поэтому порядок наводим в памяти.
    public async Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await db.Users.AsNoTracking().ToListAsync(cancellationToken)).OrderByDescending(u => u.CreatedAt)];
}
