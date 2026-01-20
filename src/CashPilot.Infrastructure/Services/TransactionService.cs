using CashPilot.Application.DTOs;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Entities;
using CashPilot.Domain.Enums;
using CashPilot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CashPilot.Infrastructure.Services;

public class TransactionService : ITransactionService
{
    private readonly IUserDbContextFactory _dbContextFactory;
    private readonly ICurrentUserService _currentUserService;
    private readonly IExchangeRateService _exchangeRateService;

    public TransactionService(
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

    public async Task<TransactionDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var transaction = await context.Transactions
            .Include(t => t.Category)
            .Include(t => t.Invoice)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        return transaction == null ? null : MapToDto(transaction);
    }

    public async Task<PagedResult<TransactionDto>> GetPagedAsync(TransactionFilter filter, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var query = context.Transactions
            .Include(t => t.Category)
            .Include(t => t.Invoice)
            .AsQueryable();

        if (filter.FromDate.HasValue)
            query = query.Where(t => t.TransactionDate >= filter.FromDate.Value);

        if (filter.ToDate.HasValue)
            query = query.Where(t => t.TransactionDate <= filter.ToDate.Value);

        if (filter.CategoryId.HasValue)
            query = query.Where(t => t.CategoryId == filter.CategoryId.Value);

        if (filter.Type.HasValue)
            query = query.Where(t => t.Type == filter.Type.Value);

        if (!string.IsNullOrWhiteSpace(filter.Currency))
            query = query.Where(t => t.OriginalCurrency == filter.Currency);

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
            query = query.Where(t => t.Description != null && t.Description.Contains(filter.SearchText));

        var totalCount = await query.CountAsync(cancellationToken);

        query = filter.SortBy switch
        {
            "Amount" => filter.SortDescending ? query.OrderByDescending(t => t.Amount) : query.OrderBy(t => t.Amount),
            _ => filter.SortDescending ? query.OrderByDescending(t => t.TransactionDate) : query.OrderBy(t => t.TransactionDate)
        };

        var items = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TransactionDto>
        {
            Items = items.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = filter.Page,
            PageSize = filter.PageSize
        };
    }

    public async Task<TransactionDto> CreateAsync(CreateTransactionDto dto, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var userId = _currentUserService.UserId!.Value;

        var rateResult = await _exchangeRateService.GetExchangeRateAsync(dto.Currency, "EUR", dto.TransactionDate, cancellationToken);

        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CategoryId = dto.CategoryId,
            Type = dto.Type,
            IncomeType = dto.IncomeType,
            OriginalAmount = dto.Amount,
            OriginalCurrency = dto.Currency,
            Amount = dto.Amount * rateResult.Rate,
            ExchangeRate = rateResult.Rate,
            ExchangeRateEstimated = rateResult.IsEstimated,
            TransactionDate = dto.TransactionDate,
            Description = dto.Description,
            InvoiceId = dto.InvoiceId,
            CreatedAt = DateTime.UtcNow
        };

        context.Transactions.Add(transaction);

        if (rateResult.IsEstimated && dto.Currency != "EUR")
        {
            context.PendingExchangeRateUpdates.Add(new PendingExchangeRateUpdate
            {
                Id = Guid.NewGuid(),
                TransactionId = transaction.Id,
                BaseCurrency = dto.Currency,
                TargetCurrency = "EUR",
                Date = dto.TransactionDate,
                RetryCount = 0,
                CreatedAt = DateTime.UtcNow
            });
        }

        await context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(transaction.Id, cancellationToken) ?? throw new InvalidOperationException("Failed to create transaction");
    }

    public async Task<TransactionDto> UpdateAsync(UpdateTransactionDto dto, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var transaction = await context.Transactions.FindAsync([dto.Id], cancellationToken)
            ?? throw new InvalidOperationException("Transaction not found");

        var rateResult = await _exchangeRateService.GetExchangeRateAsync(dto.Currency, "EUR", dto.TransactionDate, cancellationToken);

        transaction.CategoryId = dto.CategoryId;
        transaction.Type = dto.Type;
        transaction.IncomeType = dto.IncomeType;
        transaction.OriginalAmount = dto.Amount;
        transaction.OriginalCurrency = dto.Currency;
        transaction.Amount = dto.Amount * rateResult.Rate;
        transaction.ExchangeRate = rateResult.Rate;
        transaction.ExchangeRateEstimated = rateResult.IsEstimated;
        transaction.TransactionDate = dto.TransactionDate;
        transaction.Description = dto.Description;

        await context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(transaction.Id, cancellationToken) ?? throw new InvalidOperationException("Failed to update transaction");
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var transaction = await context.Transactions.FindAsync([id], cancellationToken);
        if (transaction != null)
        {
            context.Transactions.Remove(transaction);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task DeleteBulkAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var transactions = await context.Transactions
            .Where(t => ids.Contains(t.Id))
            .ToListAsync(cancellationToken);

        context.Transactions.RemoveRange(transactions);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateCategoryBulkAsync(IEnumerable<Guid> transactionIds, Guid categoryId, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var transactions = await context.Transactions
            .Where(t => transactionIds.Contains(t.Id))
            .ToListAsync(cancellationToken);

        foreach (var transaction in transactions)
        {
            transaction.CategoryId = categoryId;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static TransactionDto MapToDto(Transaction t) => new()
    {
        Id = t.Id,
        Type = t.Type,
        IncomeType = t.IncomeType,
        Amount = t.Amount,
        OriginalAmount = t.OriginalAmount,
        OriginalCurrency = t.OriginalCurrency,
        ExchangeRate = t.ExchangeRate,
        ExchangeRateEstimated = t.ExchangeRateEstimated,
        TransactionDate = t.TransactionDate,
        Description = t.Description,
        CategoryId = t.CategoryId,
        CategoryName = t.Category?.Name,
        CategoryColor = t.Category?.Color,
        InvoiceId = t.InvoiceId,
        InvoiceNumber = t.Invoice?.InvoiceNumber,
        IsRecurring = t.IsRecurring,
        CreatedAt = t.CreatedAt
    };
}
