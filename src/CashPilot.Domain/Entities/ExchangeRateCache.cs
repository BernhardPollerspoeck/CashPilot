namespace CashPilot.Domain.Entities;

public class ExchangeRateCache
{
    public Guid Id { get; set; }
    public required string BaseCurrency { get; set; }
    public required string TargetCurrency { get; set; }
    public decimal Rate { get; set; }
    public DateOnly Date { get; set; }
    public bool IsEstimated { get; set; }
    public DateTime FetchedAt { get; set; }
}
