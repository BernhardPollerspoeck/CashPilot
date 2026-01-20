using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Entities;
using CashPilot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CashPilot.Infrastructure.Services;

public class ExchangeRateService : IExchangeRateService
{
    private readonly HttpClient _httpClient;
    private readonly IUserDbContextFactory _dbContextFactory;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<ExchangeRateService> _logger;

    private const string BaseUrl = "https://api.frankfurter.dev/v1";

    public ExchangeRateService(
        HttpClient httpClient,
        IUserDbContextFactory dbContextFactory,
        ICurrentUserService currentUserService,
        ILogger<ExchangeRateService> logger)
    {
        _httpClient = httpClient;
        _dbContextFactory = dbContextFactory;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<ExchangeRateResult> GetExchangeRateAsync(
        string fromCurrency,
        string toCurrency,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        fromCurrency = fromCurrency.ToUpperInvariant();
        toCurrency = toCurrency.ToUpperInvariant();

        if (fromCurrency == toCurrency)
            return new ExchangeRateResult(1m, false);

        if (!_currentUserService.UserId.HasValue)
            return new ExchangeRateResult(1m, true, "User not authenticated");

        var context = (UserDbContext)_dbContextFactory.CreateDbContext(_currentUserService.UserId.Value);

        var cached = await context.ExchangeRateCache
            .FirstOrDefaultAsync(c =>
                c.BaseCurrency == fromCurrency &&
                c.TargetCurrency == toCurrency &&
                c.Date == date,
                cancellationToken);

        if (cached != null)
            return new ExchangeRateResult(cached.Rate, cached.IsEstimated);

        try
        {
            var dateStr = date.ToString("yyyy-MM-dd");
            var url = $"{BaseUrl}/{dateStr}?base={fromCurrency}&symbols={toCurrency}";

            var response = await _httpClient.GetFromJsonAsync<FrankfurterResponse>(url, cancellationToken);

            if (response?.Rates == null || !response.Rates.TryGetValue(toCurrency, out var rate))
            {
                return await GetFallbackRateAsync(context, fromCurrency, toCurrency, date, "Rate not found in response", cancellationToken);
            }

            await CacheRateAsync(context, fromCurrency, toCurrency, date, rate, false, cancellationToken);

            return new ExchangeRateResult(rate, false);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Failed to fetch exchange rate for {From} to {To} on {Date}", fromCurrency, toCurrency, date);
            return await GetFallbackRateAsync(context, fromCurrency, toCurrency, date, ex.Message, cancellationToken);
        }
    }

    public async Task<decimal> ConvertToEurAsync(
        decimal amount,
        string fromCurrency,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        var result = await GetExchangeRateAsync(fromCurrency, "EUR", date, cancellationToken);
        return amount * result.Rate;
    }

    private async Task<ExchangeRateResult> GetFallbackRateAsync(
        UserDbContext context,
        string fromCurrency,
        string toCurrency,
        DateOnly date,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        var lastKnown = await context.ExchangeRateCache
            .Where(c => c.BaseCurrency == fromCurrency && c.TargetCurrency == toCurrency)
            .OrderByDescending(c => c.Date)
            .FirstOrDefaultAsync(cancellationToken);

        if (lastKnown != null)
        {
            await CacheRateAsync(context, fromCurrency, toCurrency, date, lastKnown.Rate, true, cancellationToken);
            return new ExchangeRateResult(lastKnown.Rate, true, errorMessage);
        }

        return new ExchangeRateResult(1m, true, $"No fallback rate available: {errorMessage}");
    }

    private static async Task CacheRateAsync(
        UserDbContext context,
        string fromCurrency,
        string toCurrency,
        DateOnly date,
        decimal rate,
        bool isEstimated,
        CancellationToken cancellationToken)
    {
        var cache = new ExchangeRateCache
        {
            Id = Guid.NewGuid(),
            BaseCurrency = fromCurrency,
            TargetCurrency = toCurrency,
            Date = date,
            Rate = rate,
            IsEstimated = isEstimated,
            FetchedAt = DateTime.UtcNow
        };

        context.ExchangeRateCache.Add(cache);
        await context.SaveChangesAsync(cancellationToken);
    }

    private record FrankfurterResponse(
        [property: JsonPropertyName("rates")] Dictionary<string, decimal>? Rates);
}
