using CashPilot.Domain.Enums;

namespace CashPilot.Domain.Entities;

public class Invoice
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string InvoiceNumber { get; set; }
    public required string CustomerName { get; set; }

    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    public decimal AmountEur { get; set; }
    public decimal ExchangeRate { get; set; }

    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public InvoiceStatus Status { get; set; }
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<InvoicePayment> Payments { get; set; } = [];
    public ICollection<Transaction> Transactions { get; set; } = [];
}
