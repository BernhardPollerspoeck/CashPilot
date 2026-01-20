using CashPilot.Domain.Enums;

namespace CashPilot.Domain.Entities;

public class RecurringTransaction
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? CategoryId { get; set; }
    public TransactionType Type { get; set; }
    public IncomeType? IncomeType { get; set; }

    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    public string? Description { get; set; }

    public RecurrenceInterval Interval { get; set; }
    public int IntervalValue { get; set; } = 1;
    public int? DayOfMonth { get; set; }
    public DayOfWeek? DayOfWeek { get; set; }

    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateOnly? LastGeneratedDate { get; set; }
    public DateOnly NextDueDate { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public Category? Category { get; set; }
    public ICollection<Transaction> GeneratedTransactions { get; set; } = [];
}
