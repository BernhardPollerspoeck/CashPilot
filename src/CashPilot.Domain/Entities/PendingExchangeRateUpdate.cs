namespace CashPilot.Domain.Entities;

public class PendingExchangeRateUpdate
{
    public Guid Id { get; set; }
    public Guid TransactionId { get; set; }
    public required string BaseCurrency { get; set; }
    public required string TargetCurrency { get; set; }
    public DateOnly Date { get; set; }
    public int RetryCount { get; set; }
    public DateTime? LastRetryAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public Transaction? Transaction { get; set; }
}
