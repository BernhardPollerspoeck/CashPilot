namespace CashPilot.Application.DTOs;

public record DashboardDto
{
    public decimal CurrentBalance { get; init; }
    public decimal MonthlyIncome { get; init; }
    public decimal MonthlyExpenses { get; init; }
    public decimal MonthlyNet { get; init; }
    public List<MonthlyTrendDto> Trends { get; init; } = [];
    public List<CategoryExpenseDto> TopExpenseCategories { get; init; } = [];
    public List<InvoiceDto> OpenInvoices { get; init; } = [];
    public int TotalTransactionsThisMonth { get; init; }
}

public record MonthlyTrendDto
{
    public int Year { get; init; }
    public int Month { get; init; }
    public string MonthName { get; init; } = string.Empty;
    public decimal Income { get; init; }
    public decimal Expenses { get; init; }
    public decimal Net { get; init; }
}

public record CategoryExpenseDto
{
    public Guid CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string? CategoryColor { get; init; }
    public decimal Amount { get; init; }
    public decimal Percentage { get; init; }
}
