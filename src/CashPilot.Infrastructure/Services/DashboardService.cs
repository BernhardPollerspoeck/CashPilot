using CashPilot.Application.DTOs;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Enums;
using CashPilot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CashPilot.Infrastructure.Services;

public class DashboardService : IDashboardService
{
    private readonly IUserDbContextFactory _dbContextFactory;
    private readonly ICurrentUserService _currentUserService;

    public DashboardService(IUserDbContextFactory dbContextFactory, ICurrentUserService currentUserService)
    {
        _dbContextFactory = dbContextFactory;
        _currentUserService = currentUserService;
    }

    private UserDbContext GetContext()
    {
        if (!_currentUserService.UserId.HasValue)
            throw new InvalidOperationException("User not authenticated");
        return (UserDbContext)_dbContextFactory.CreateDbContext(_currentUserService.UserId.Value);
    }

    public async Task<DashboardDto> GetDashboardAsync(int trendMonths = 6, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startOfMonth = new DateOnly(today.Year, today.Month, 1);
        var startOfTrendPeriod = startOfMonth.AddMonths(-trendMonths + 1);

        var allTransactions = await context.Transactions
            .Include(t => t.Category)
            .Where(t => t.TransactionDate >= startOfTrendPeriod)
            .ToListAsync(cancellationToken);

        var totalIncome = allTransactions
            .Where(t => t.Type == TransactionType.Income || t.Type == TransactionType.OpeningBalance)
            .Sum(t => t.Amount);

        var totalExpenses = allTransactions
            .Where(t => t.Type == TransactionType.Expense)
            .Sum(t => t.Amount);

        var currentBalance = totalIncome - totalExpenses;

        var monthlyTransactions = allTransactions
            .Where(t => t.TransactionDate >= startOfMonth)
            .ToList();

        var monthlyIncome = monthlyTransactions
            .Where(t => t.Type == TransactionType.Income)
            .Sum(t => t.Amount);

        var monthlyExpenses = monthlyTransactions
            .Where(t => t.Type == TransactionType.Expense)
            .Sum(t => t.Amount);

        var trends = new List<MonthlyTrendDto>();
        for (var i = 0; i < trendMonths; i++)
        {
            var monthStart = startOfMonth.AddMonths(-trendMonths + 1 + i);
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);

            var monthTransactions = allTransactions
                .Where(t => t.TransactionDate >= monthStart && t.TransactionDate <= monthEnd)
                .ToList();

            var income = monthTransactions.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount);
            var expenses = monthTransactions.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount);

            trends.Add(new MonthlyTrendDto
            {
                Year = monthStart.Year,
                Month = monthStart.Month,
                MonthName = monthStart.ToString("MMM yyyy"),
                Income = income,
                Expenses = expenses,
                Net = income - expenses
            });
        }

        var totalMonthlyExpenses = monthlyTransactions
            .Where(t => t.Type == TransactionType.Expense)
            .Sum(t => t.Amount);

        var topExpenseCategories = monthlyTransactions
            .Where(t => t.Type == TransactionType.Expense && t.Category != null)
            .GroupBy(t => new { t.CategoryId, t.Category!.Name, t.Category.Color })
            .Select(g => new CategoryExpenseDto
            {
                CategoryId = g.Key.CategoryId!.Value,
                CategoryName = g.Key.Name,
                CategoryColor = g.Key.Color,
                Amount = g.Sum(t => t.Amount),
                Percentage = totalMonthlyExpenses > 0 ? g.Sum(t => t.Amount) / totalMonthlyExpenses * 100 : 0
            })
            .OrderByDescending(c => c.Amount)
            .Take(5)
            .ToList();

        var openInvoices = await context.Invoices
            .Include(i => i.Payments)
            .Where(i => i.Status == InvoiceStatus.Open || i.Status == InvoiceStatus.PartiallyPaid || i.Status == InvoiceStatus.Overdue)
            .OrderBy(i => i.DueDate)
            .Take(5)
            .ToListAsync(cancellationToken);

        return new DashboardDto
        {
            CurrentBalance = currentBalance,
            MonthlyIncome = monthlyIncome,
            MonthlyExpenses = monthlyExpenses,
            MonthlyNet = monthlyIncome - monthlyExpenses,
            Trends = trends,
            TopExpenseCategories = topExpenseCategories,
            OpenInvoices = openInvoices.Select(i =>
            {
                var paidAmount = i.Payments.Sum(p => p.AmountEur);
                return new InvoiceDto
                {
                    Id = i.Id,
                    InvoiceNumber = i.InvoiceNumber,
                    CustomerName = i.CustomerName,
                    Amount = i.Amount,
                    Currency = i.Currency,
                    AmountEur = i.AmountEur,
                    IssueDate = i.IssueDate,
                    DueDate = i.DueDate,
                    Status = i.Status,
                    PaidAmount = paidAmount,
                    RemainingAmount = i.AmountEur - paidAmount
                };
            }).ToList(),
            TotalTransactionsThisMonth = monthlyTransactions.Count
        };
    }
}
