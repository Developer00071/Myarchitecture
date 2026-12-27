namespace MyArchitecture.Domain.Accounts;

public enum UserRole { User, Admin }

public sealed record User
{
    public required Guid Id { get; init; }
    /// <summary>Всегда в нижнем регистре: по нему человек входит.</summary>
    public required string Email { get; init; }
    public required string Name { get; init; }
    public required string PasswordHash { get; init; }
    public UserRole Role { get; init; }
    public bool IsBlocked { get; init; }
    /// <summary>Меняется вместе с паролем: сеансы, открытые со старым значением, закрываются.</summary>
    public required Guid Stamp { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}
