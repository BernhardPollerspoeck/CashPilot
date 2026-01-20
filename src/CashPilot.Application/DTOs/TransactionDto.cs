using CashPilot.Domain.Enums;

namespace CashPilot.Application.DTOs;

public record TransactionDto
{
    public Guid Id { get; init; }
    public TransactionType Type { get; init; }
    public IncomeType? IncomeType { get; init; }
    public decimal Amount { get; init; }
    public decimal OriginalAmount { get; init; }
    public string OriginalCurrency { get; init; } = "EUR";
    public decimal ExchangeRate { get; init; }
    public bool ExchangeRateEstimated { get; init; }
    public DateOnly TransactionDate { get; init; }
    public string? Description { get; init; }
    public Guid? CategoryId { get; init; }
    public string? CategoryName { get; init; }
    public string? CategoryColor { get; init; }
    public Guid? InvoiceId { get; init; }
    public string? InvoiceNumber { get; init; }
    public bool IsRecurring { get; init; }
    public DateTime CreatedAt { get; init; }
}

public record CreateTransactionDto
{
    public TransactionType Type { get; init; }
    public IncomeType? IncomeType { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "EUR";
    public DateOnly TransactionDate { get; init; }
    public string? Description { get; init; }
    public Guid? CategoryId { get; init; }
    public Guid? InvoiceId { get; init; }
}

public record UpdateTransactionDto
{
    public Guid Id { get; init; }
    public TransactionType Type { get; init; }
    public IncomeType? IncomeType { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "EUR";
    public DateOnly TransactionDate { get; init; }
    public string? Description { get; init; }
    public Guid? CategoryId { get; init; }
}
