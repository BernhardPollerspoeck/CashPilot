using System.Net.Http.Json;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Entities;
using CashPilot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CashPilot.Infrastructure.BackgroundServices;

public class RecurringTransactionGeneratorService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<RecurringTransactionGeneratorService> _logger;
    private readonly TimeSpan _interval = TimeSpan.FromHours(1);

    public RecurringTransactionGeneratorService(
        IServiceProvider serviceProvider,
        ILogger<RecurringTransactionGeneratorService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await GenerateTransactionsForAllUsersAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating recurring transactions");
            }

            await Task.Delay(_interval, stoppingToken);
        }
    }

    private async Task GenerateTransactionsForAllUsersAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContextFactory = scope.ServiceProvider.GetRequiredService<IUserDbContextFactory>();
        var exchangeRateService = scope.ServiceProvider.GetRequiredService<IExchangeRateService>();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var userId in dbContextFactory.GetAllUserIds())
        {
            try
            {
                var context = (UserDbContext)dbContextFactory.CreateDbContext(userId);

                var dueItems = await context.RecurringTransactions
                    .Where(r => r.IsActive && r.NextDueDate <= today)
                    .Where(r => r.EndDate == null || r.EndDate >= today)
                    .ToListAsync(cancellationToken);

                if (dueItems.Count == 0)
                    continue;

                _logger.LogInformation(
                    "Generating {Count} recurring transactions for user {UserId}",
                    dueItems.Count, userId);

                foreach (var recurring in dueItems)
                {
                    decimal rate = 1m;
                    bool isEstimated = false;

                    if (recurring.Currency != "EUR")
                    {
                        try
                        {
                            var rateResult = await GetExchangeRateAsync(
                                recurring.Currency, "EUR", recurring.NextDueDate, scope.ServiceProvider, cancellationToken);
                            rate = rateResult.Rate;
                            isEstimated = rateResult.IsEstimated;
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Failed to get exchange rate, using 1:1");
                            isEstimated = true;
                        }
                    }

                    var transaction = new Transaction
                    {
                        Id = Guid.NewGuid(),
                        UserId = recurring.UserId,
                        CategoryId = recurring.CategoryId,
                        Type = recurring.Type,
                        IncomeType = recurring.IncomeType,
                        OriginalAmount = recurring.Amount,
                        OriginalCurrency = recurring.Currency,
                        Amount = recurring.Amount * rate,
                        ExchangeRate = rate,
                        ExchangeRateEstimated = isEstimated,
                        TransactionDate = recurring.NextDueDate,
                        Description = recurring.Description,
                        IsRecurring = true,
                        RecurringTransactionId = recurring.Id,
                        CreatedAt = DateTime.UtcNow
                    };

                    context.Transactions.Add(transaction);

                    recurring.LastGeneratedDate = recurring.NextDueDate;
                    recurring.NextDueDate = CalculateNextDueDate(recurring);

                    if (recurring.EndDate.HasValue && recurring.NextDueDate > recurring.EndDate.Value)
                    {
                        recurring.IsActive = false;
                    }
                }

                await context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating recurring transactions for user {UserId}", userId);
            }
        }
    }

    private static async Task<(decimal Rate, bool IsEstimated)> GetExchangeRateAsync(
        string fromCurrency, string toCurrency, DateOnly date,
        IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var httpClient = serviceProvider.GetRequiredService<HttpClient>();
        var url = $"https://api.frankfurter.dev/v1/{date:yyyy-MM-dd}?base={fromCurrency}&symbols={toCurrency}";

        var response = await httpClient.GetFromJsonAsync<Dictionary<string, object>>(url, cancellationToken);
        if (response?.TryGetValue("rates", out var ratesObj) == true &&
            ratesObj is System.Text.Json.JsonElement ratesElement &&
            ratesElement.TryGetProperty(toCurrency, out var rateElement))
        {
            return (rateElement.GetDecimal(), false);
        }

        return (1m, true);
    }

    private static DateOnly CalculateNextDueDate(RecurringTransaction recurring)
    {
        var current = recurring.NextDueDate;

        return recurring.Interval switch
        {
            Domain.Enums.RecurrenceInterval.Daily => current.AddDays(recurring.IntervalValue),
            Domain.Enums.RecurrenceInterval.Weekly => current.AddDays(7 * recurring.IntervalValue),
            Domain.Enums.RecurrenceInterval.Monthly => AddMonths(current, recurring.IntervalValue, recurring.DayOfMonth),
            Domain.Enums.RecurrenceInterval.Yearly => current.AddYears(recurring.IntervalValue),
            _ => current.AddMonths(1)
        };
    }

    private static DateOnly AddMonths(DateOnly date, int months, int? targetDay)
    {
        var newDate = date.AddMonths(months);
        if (targetDay.HasValue)
        {
            var maxDay = DateTime.DaysInMonth(newDate.Year, newDate.Month);
            var day = Math.Min(targetDay.Value, maxDay);
            return new DateOnly(newDate.Year, newDate.Month, day);
        }
        return newDate;
    }
}
