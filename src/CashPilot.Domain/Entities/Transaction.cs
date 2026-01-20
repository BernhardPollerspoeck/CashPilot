using CashPilot.Domain.Enums;

namespace CashPilot.Domain.Entities;

public class Transaction
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? CategoryId { get; set; }
    public TransactionType Type { get; set; }
    public IncomeType? IncomeType { get; set; }

    public decimal Amount { get; set; }
    public decimal OriginalAmount { get; set; }
    public required string OriginalCurrency { get; set; }
    public decimal ExchangeRate { get; set; }
    public bool ExchangeRateEstimated { get; set; }

    public DateOnly TransactionDate { get; set; }
    public string? Description { get; set; }

    public Guid? InvoiceId { get; set; }

    public bool IsRecurring { get; set; }
    public string? RecurrenceRule { get; set; }
    public Guid? RecurringTransactionId { get; set; }

    public DateTime CreatedAt { get; set; }

    public Category? Category { get; set; }
    public Invoice? Invoice { get; set; }
    public RecurringTransaction? RecurringTransaction { get; set; }
    public ICollection<InvoicePayment> InvoicePayments { get; set; } = [];
}
