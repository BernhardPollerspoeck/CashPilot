namespace CashPilot.Application.Interfaces;

public interface IExchangeRateService
{
    Task<ExchangeRateResult> GetExchangeRateAsync(
        string fromCurrency,
        string toCurrency,
        DateOnly date,
        CancellationToken cancellationToken = default);

    Task<decimal> ConvertToEurAsync(
        decimal amount,
        string fromCurrency,
        DateOnly date,
        CancellationToken cancellationToken = default);
}

public record ExchangeRateResult(
    decimal Rate,
    bool IsEstimated,
    string? ErrorMessage = null);
