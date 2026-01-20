using CashPilot.Domain.Enums;

namespace CashPilot.Application.DTOs;

public record RecurringTransactionDto
{
    public Guid Id { get; init; }
    public TransactionType Type { get; init; }
    public IncomeType? IncomeType { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "EUR";
    public string? Description { get; init; }
    public Guid? CategoryId { get; init; }
    public string? CategoryName { get; init; }
    public string? CategoryColor { get; init; }
    public RecurrenceInterval Interval { get; init; }
    public int IntervalValue { get; init; }
    public int? DayOfMonth { get; init; }
    public DayOfWeek? DayOfWeek { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public DateOnly NextDueDate { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
}

public record CreateRecurringTransactionDto
{
    public TransactionType Type { get; init; }
    public IncomeType? IncomeType { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "EUR";
    public string? Description { get; init; }
    public Guid? CategoryId { get; init; }
    public RecurrenceInterval Interval { get; init; }
    public int IntervalValue { get; init; } = 1;
    public int? DayOfMonth { get; init; }
    public DayOfWeek? DayOfWeek { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
}
