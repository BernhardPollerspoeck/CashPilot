using CashPilot.Domain.Enums;

namespace CashPilot.Domain.Entities;

public class Category
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string Name { get; set; }
    public CategoryType Type { get; set; }
    public string? Icon { get; set; }
    public string? Color { get; set; }
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }

    public ICollection<Transaction> Transactions { get; set; } = [];
}
