using CashPilot.Application.DTOs;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Entities;
using CashPilot.Domain.Enums;
using CashPilot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CashPilot.Infrastructure.Services;

public class RecurringTransactionService : IRecurringTransactionService
{
    private readonly IUserDbContextFactory _dbContextFactory;
    private readonly ICurrentUserService _currentUserService;
    private readonly IExchangeRateService _exchangeRateService;

    public RecurringTransactionService(
        IUserDbContextFactory dbContextFactory,
        ICurrentUserService currentUserService,
        IExchangeRateService exchangeRateService)
    {
        _dbContextFactory = dbContextFactory;
        _currentUserService = currentUserService;
        _exchangeRateService = exchangeRateService;
    }

    private UserDbContext GetContext()
    {
        if (!_currentUserService.UserId.HasValue)
            throw new InvalidOperationException("User not authenticated");
        return (UserDbContext)_dbContextFactory.CreateDbContext(_currentUserService.UserId.Value);
    }

    public async Task<List<RecurringTransactionDto>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var query = context.RecurringTransactions
            .Include(r => r.Category)
            .AsQueryable();

        if (activeOnly)
            query = query.Where(r => r.IsActive);

        var items = await query
            .OrderBy(r => r.NextDueDate)
            .ToListAsync(cancellationToken);

        return items.Select(MapToDto).ToList();
    }

    public async Task<RecurringTransactionDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var item = await context.RecurringTransactions
            .Include(r => r.Category)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        return item == null ? null : MapToDto(item);
    }

    public async Task<RecurringTransactionDto> CreateAsync(CreateRecurringTransactionDto dto, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var userId = _currentUserService.UserId!.Value;

        var recurring = new RecurringTransaction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CategoryId = dto.CategoryId,
            Type = dto.Type,
            IncomeType = dto.IncomeType,
            Amount = dto.Amount,
            Currency = dto.Currency,
            Description = dto.Description,
            Interval = dto.Interval,
            IntervalValue = dto.IntervalValue,
            DayOfMonth = dto.DayOfMonth,
            DayOfWeek = dto.DayOfWeek,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            NextDueDate = CalculateNextDueDate(dto.StartDate, dto.Interval, dto.IntervalValue, dto.DayOfMonth, dto.DayOfWeek),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        context.RecurringTransactions.Add(recurring);
        await context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(recurring.Id, cancellationToken) ?? throw new InvalidOperationException("Failed to create recurring transaction");
    }

    public async Task<RecurringTransactionDto> UpdateAsync(Guid id, CreateRecurringTransactionDto dto, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var recurring = await context.RecurringTransactions.FindAsync([id], cancellationToken)
            ?? throw new InvalidOperationException("Recurring transaction not found");

        recurring.CategoryId = dto.CategoryId;
        recurring.Type = dto.Type;
        recurring.IncomeType = dto.IncomeType;
        recurring.Amount = dto.Amount;
        recurring.Currency = dto.Currency;
        recurring.Description = dto.Description;
        recurring.Interval = dto.Interval;
        recurring.IntervalValue = dto.IntervalValue;
        recurring.DayOfMonth = dto.DayOfMonth;
        recurring.DayOfWeek = dto.DayOfWeek;
        recurring.StartDate = dto.StartDate;
        recurring.EndDate = dto.EndDate;

        await context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(recurring.Id, cancellationToken) ?? throw new InvalidOperationException("Failed to update recurring transaction");
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var item = await context.RecurringTransactions.FindAsync([id], cancellationToken);
        if (item != null)
        {
            context.RecurringTransactions.Remove(item);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var item = await context.RecurringTransactions.FindAsync([id], cancellationToken);
        if (item != null)
        {
            item.IsActive = false;
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task GenerateDueTransactionsAsync(CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var dueItems = await context.RecurringTransactions
            .Where(r => r.IsActive && r.NextDueDate <= today)
            .Where(r => r.EndDate == null || r.EndDate >= today)
            .ToListAsync(cancellationToken);

        foreach (var recurring in dueItems)
        {
            var rateResult = await _exchangeRateService.GetExchangeRateAsync(
                recurring.Currency, "EUR", recurring.NextDueDate, cancellationToken);

            var transaction = new Transaction
            {
                Id = Guid.NewGuid(),
                UserId = recurring.UserId,
                CategoryId = recurring.CategoryId,
                Type = recurring.Type,
                IncomeType = recurring.IncomeType,
                OriginalAmount = recurring.Amount,
                OriginalCurrency = recurring.Currency,
                Amount = recurring.Amount * rateResult.Rate,
                ExchangeRate = rateResult.Rate,
                ExchangeRateEstimated = rateResult.IsEstimated,
                TransactionDate = recurring.NextDueDate,
                Description = recurring.Description,
                IsRecurring = true,
                RecurringTransactionId = recurring.Id,
                CreatedAt = DateTime.UtcNow
            };

            context.Transactions.Add(transaction);

            recurring.LastGeneratedDate = recurring.NextDueDate;
            recurring.NextDueDate = CalculateNextDueDate(
                recurring.NextDueDate.AddDays(1),
                recurring.Interval,
                recurring.IntervalValue,
                recurring.DayOfMonth,
                recurring.DayOfWeek);

            if (recurring.EndDate.HasValue && recurring.NextDueDate > recurring.EndDate.Value)
            {
                recurring.IsActive = false;
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static DateOnly CalculateNextDueDate(DateOnly fromDate, RecurrenceInterval interval, int intervalValue, int? dayOfMonth, DayOfWeek? dayOfWeek)
    {
        return interval switch
        {
            RecurrenceInterval.Daily => fromDate,
            RecurrenceInterval.Weekly => GetNextWeekday(fromDate, dayOfWeek ?? DayOfWeek.Monday),
            RecurrenceInterval.Monthly => GetNextMonthlyDate(fromDate, dayOfMonth ?? 1),
            RecurrenceInterval.Yearly => new DateOnly(fromDate.Year, fromDate.Month, Math.Min(dayOfMonth ?? fromDate.Day, DateTime.DaysInMonth(fromDate.Year, fromDate.Month))),
            _ => fromDate
        };
    }

    private static DateOnly GetNextWeekday(DateOnly fromDate, DayOfWeek targetDay)
    {
        var daysUntilTarget = ((int)targetDay - (int)fromDate.DayOfWeek + 7) % 7;
        if (daysUntilTarget == 0) daysUntilTarget = 7;
        return fromDate.AddDays(daysUntilTarget);
    }

    private static DateOnly GetNextMonthlyDate(DateOnly fromDate, int dayOfMonth)
    {
        var targetDay = Math.Min(dayOfMonth, DateTime.DaysInMonth(fromDate.Year, fromDate.Month));
        var result = new DateOnly(fromDate.Year, fromDate.Month, targetDay);

        if (result < fromDate)
        {
            result = result.AddMonths(1);
            targetDay = Math.Min(dayOfMonth, DateTime.DaysInMonth(result.Year, result.Month));
            result = new DateOnly(result.Year, result.Month, targetDay);
        }

        return result;
    }

    private static RecurringTransactionDto MapToDto(RecurringTransaction r) => new()
    {
        Id = r.Id,
        Type = r.Type,
        IncomeType = r.IncomeType,
        Amount = r.Amount,
        Currency = r.Currency,
        Description = r.Description,
        CategoryId = r.CategoryId,
        CategoryName = r.Category?.Name,
        CategoryColor = r.Category?.Color,
        Interval = r.Interval,
        IntervalValue = r.IntervalValue,
        DayOfMonth = r.DayOfMonth,
        DayOfWeek = r.DayOfWeek,
        StartDate = r.StartDate,
        EndDate = r.EndDate,
        NextDueDate = r.NextDueDate,
        IsActive = r.IsActive,
        CreatedAt = r.CreatedAt
    };
}
