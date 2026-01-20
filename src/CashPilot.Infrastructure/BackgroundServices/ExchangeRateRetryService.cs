using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Entities;
using CashPilot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CashPilot.Infrastructure.BackgroundServices;

public class ExchangeRateRetryService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ExchangeRateRetryService> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromHours(6);
    private const int MaxRetries = 10;
    private const string BaseUrl = "https://api.frankfurter.dev/v1";

    public ExchangeRateRetryService(IServiceProvider serviceProvider, ILogger<ExchangeRateRetryService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingUpdatesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing pending exchange rate updates");
            }

            await Task.Delay(_interval, stoppingToken);
        }
    }

    private async Task ProcessPendingUpdatesAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContextFactory = scope.ServiceProvider.GetRequiredService<IUserDbContextFactory>();
        var httpClient = scope.ServiceProvider.GetRequiredService<HttpClient>();

        foreach (var userId in dbContextFactory.GetAllUserIds())
        {
            try
            {
                var context = (UserDbContext)dbContextFactory.CreateDbContext(userId);

                var pendingUpdates = await context.PendingExchangeRateUpdates
                    .Where(p => p.RetryCount < MaxRetries)
                    .ToListAsync(cancellationToken);

                foreach (var pending in pendingUpdates)
                {
                    try
                    {
                        var dateStr = pending.Date.ToString("yyyy-MM-dd");
                        var url = $"{BaseUrl}/{dateStr}?base={pending.BaseCurrency}&symbols={pending.TargetCurrency}";

                        var response = await httpClient.GetFromJsonAsync<FrankfurterResponse>(url, cancellationToken);

                        if (response?.Rates != null && response.Rates.TryGetValue(pending.TargetCurrency, out var rate))
                        {
                            var transaction = await context.Transactions.FindAsync([pending.TransactionId], cancellationToken);
                            if (transaction != null)
                            {
                                transaction.ExchangeRate = rate;
                                transaction.Amount = transaction.OriginalAmount * rate;
                                transaction.ExchangeRateEstimated = false;
                            }

                            var existingCache = await context.ExchangeRateCache
                                .FirstOrDefaultAsync(c =>
                                    c.BaseCurrency == pending.BaseCurrency &&
                                    c.TargetCurrency == pending.TargetCurrency &&
                                    c.Date == pending.Date,
                                    cancellationToken);

                            if (existingCache != null)
                            {
                                existingCache.Rate = rate;
                                existingCache.IsEstimated = false;
                                existingCache.FetchedAt = DateTime.UtcNow;
                            }
                            else
                            {
                                context.ExchangeRateCache.Add(new ExchangeRateCache
                                {
                                    Id = Guid.NewGuid(),
                                    BaseCurrency = pending.BaseCurrency,
                                    TargetCurrency = pending.TargetCurrency,
                                    Date = pending.Date,
                                    Rate = rate,
                                    IsEstimated = false,
                                    FetchedAt = DateTime.UtcNow
                                });
                            }

                            context.PendingExchangeRateUpdates.Remove(pending);

                            _logger.LogInformation(
                                "Successfully updated exchange rate for transaction {TransactionId}: {Rate}",
                                pending.TransactionId, rate);
                        }
                        else
                        {
                            pending.RetryCount++;
                            pending.LastRetryAt = DateTime.UtcNow;
                        }
                    }
                    catch (HttpRequestException ex)
                    {
                        _logger.LogWarning(ex,
                            "Failed to fetch exchange rate for pending update {Id}, retry {Retry}",
                            pending.Id, pending.RetryCount + 1);

                        pending.RetryCount++;
                        pending.LastRetryAt = DateTime.UtcNow;
                    }
                }

                var expiredUpdates = await context.PendingExchangeRateUpdates
                    .Where(p => p.RetryCount >= MaxRetries)
                    .ToListAsync(cancellationToken);

                if (expiredUpdates.Count > 0)
                {
                    _logger.LogWarning("Removing {Count} pending updates that exceeded max retries", expiredUpdates.Count);
                    context.PendingExchangeRateUpdates.RemoveRange(expiredUpdates);
                }

                await context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing pending updates for user {UserId}", userId);
            }
        }
    }

    private record FrankfurterResponse(
        [property: JsonPropertyName("rates")] Dictionary<string, decimal>? Rates);
}
