using System.Text.Json;
using CashPilot.Application.Interfaces;
using CashPilot.Infrastructure.Data;

namespace CashPilot.Infrastructure.Services;

public class DataExportService : IDataExportService
{
    private readonly IUserDbContextFactory _dbContextFactory;
    private readonly ICurrentUserService _currentUserService;

    public DataExportService(
        IUserDbContextFactory dbContextFactory,
        ICurrentUserService currentUserService)
    {
        _dbContextFactory = dbContextFactory;
        _currentUserService = currentUserService;
    }

    public async Task<byte[]> ExportDatabaseAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
        {
            throw new InvalidOperationException("User not authenticated");
        }

        var dataDirectory = Path.Combine(Directory.GetCurrentDirectory(), "data");
        var dbPath = Path.Combine(dataDirectory, $"{userId.Value}.db");

        if (!File.Exists(dbPath))
        {
            throw new FileNotFoundException("User database not found");
        }

        return await File.ReadAllBytesAsync(dbPath, cancellationToken);
    }

    public async Task<string> ExportAsJsonAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
        {
            throw new InvalidOperationException("User not authenticated");
        }

        var dbContext = _dbContextFactory.CreateDbContext(userId.Value);
        if (dbContext is not UserDbContext userDbContext)
        {
            throw new InvalidOperationException("Database context error");
        }

        await using (userDbContext)
        {
            var exportData = new
            {
                ExportDate = DateTime.UtcNow,
                Categories = userDbContext.Categories.Select(c => new
                {
                    c.Id,
                    c.Name,
                    Type = c.Type.ToString(),
                    c.Icon,
                    c.Color,
                    c.IsDefault
                }).ToList(),
                Transactions = userDbContext.Transactions.Select(t => new
                {
                    t.Id,
                    t.TransactionDate,
                    t.Amount,
                    t.OriginalAmount,
                    t.OriginalCurrency,
                    t.ExchangeRate,
                    Type = t.Type.ToString(),
                    IncomeType = t.IncomeType.HasValue ? t.IncomeType.ToString() : null,
                    t.Description,
                    t.CategoryId,
                    t.InvoiceId,
                    t.CreatedAt
                }).ToList(),
                Invoices = userDbContext.Invoices.Select(i => new
                {
                    i.Id,
                    i.InvoiceNumber,
                    i.CustomerName,
                    i.Amount,
                    i.Currency,
                    i.IssueDate,
                    i.DueDate,
                    Status = i.Status.ToString(),
                    i.Notes,
                    i.CreatedAt,
                    Payments = i.Payments.Select(p => new
                    {
                        p.Id,
                        p.Amount,
                        p.Currency,
                        p.PaymentDate,
                        p.CreatedAt
                    }).ToList()
                }).ToList(),
                RecurringTransactions = userDbContext.RecurringTransactions.Select(r => new
                {
                    r.Id,
                    Type = r.Type.ToString(),
                    r.Amount,
                    r.Currency,
                    r.Description,
                    r.CategoryId,
                    Interval = r.Interval.ToString(),
                    r.IntervalValue,
                    r.DayOfMonth,
                    r.StartDate,
                    r.EndDate,
                    r.LastGeneratedDate,
                    r.NextDueDate,
                    r.IsActive,
                    r.CreatedAt
                }).ToList()
            };

            return JsonSerializer.Serialize(exportData, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
        }
    }
}
