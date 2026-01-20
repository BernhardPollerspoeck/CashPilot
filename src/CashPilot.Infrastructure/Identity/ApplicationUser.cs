using CashPilot.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace CashPilot.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public IncomeModel IncomeModel { get; set; }
    public string DefaultCurrency { get; set; } = "EUR";
    public bool SetupCompleted { get; set; }
    public DateTime CreatedAt { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
}

public class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string Token { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? ReplacedByToken { get; set; }
    public bool IsRevoked => RevokedAt != null;
    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
    public bool IsActive => !IsRevoked && !IsExpired;

    public ApplicationUser? User { get; set; }
}
