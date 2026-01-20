namespace CashPilot.Domain.Entities;

public class InvoicePayment
{
    public Guid Id { get; set; }
    public Guid InvoiceId { get; set; }

    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    public decimal AmountEur { get; set; }
    public decimal ExchangeRate { get; set; }

    public DateOnly PaymentDate { get; set; }
    public Guid TransactionId { get; set; }

    public DateTime CreatedAt { get; set; }

    public Invoice? Invoice { get; set; }
    public Transaction? Transaction { get; set; }
}
