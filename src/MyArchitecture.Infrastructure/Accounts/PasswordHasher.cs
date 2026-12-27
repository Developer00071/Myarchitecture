using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MyArchitecture.Application.Abstractions;

namespace MyArchitecture.Infrastructure.Accounts;

/// <summary>PBKDF2 из ASP.NET Core Identity: у каждого пароля своя соль, сам пароль нигде не хранится.</summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private static readonly object Nobody = new();
    private readonly PasswordHasher<object> _hasher = new(Options.Create(new PasswordHasherOptions { IterationCount = 210_000 }));

    public string Hash(string password) => _hasher.HashPassword(Nobody, password);
    public bool Verify(string hash, string password) => _hasher.VerifyHashedPassword(Nobody, hash, password) != PasswordVerificationResult.Failed;
}
