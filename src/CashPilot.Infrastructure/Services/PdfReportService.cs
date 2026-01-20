using CashPilot.Application.DTOs;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CashPilot.Infrastructure.Services;

public class PdfReportService : IPdfReportService
{
    private readonly ITransactionService _transactionService;

    public PdfReportService(ITransactionService transactionService)
    {
        _transactionService = transactionService;
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<byte[]> GenerateReportAsync(ReportSettings settings, CancellationToken cancellationToken = default)
    {
        // Get transactions for the period using paged result
        var filter = new TransactionFilter
        {
            FromDate = settings.FromDate,
            ToDate = settings.ToDate,
            PageSize = 10000 // Get all for report
        };

        var pagedResult = await _transactionService.GetPagedAsync(filter, cancellationToken);
        var transactions = pagedResult.Items.OrderBy(t => t.TransactionDate).ToList();

        // Calculate summaries
        var totalIncome = transactions.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount);
        var totalExpenses = transactions.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount);
        var netAmount = totalIncome - totalExpenses;

        var expensesByCategory = transactions
            .Where(t => t.Type == TransactionType.Expense && t.CategoryId.HasValue)
            .GroupBy(t => t.CategoryName)
            .Select(g => new CategorySummary { Category = g.Key ?? "Uncategorized", Amount = g.Sum(t => t.Amount) })
            .OrderByDescending(x => x.Amount)
            .ToList();

        var incomeByCategory = transactions
            .Where(t => t.Type == TransactionType.Income && t.CategoryId.HasValue)
            .GroupBy(t => t.CategoryName)
            .Select(g => new CategorySummary { Category = g.Key ?? "Uncategorized", Amount = g.Sum(t => t.Amount) })
            .OrderByDescending(x => x.Amount)
            .ToList();

        // Generate PDF
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Element(c => ComposeHeader(c, settings.FromDate, settings.ToDate));
                page.Content().Element(c => ComposeContent(c, transactions, totalIncome, totalExpenses, netAmount, expensesByCategory, incomeByCategory, settings));
                page.Footer().Element(ComposeFooter);
            });
        });

        using var stream = new MemoryStream();
        document.GeneratePdf(stream);
        return stream.ToArray();
    }

    private class CategorySummary
    {
        public string Category { get; set; } = "";
        public decimal Amount { get; set; }
    }

    private static void ComposeHeader(IContainer container, DateOnly startDate, DateOnly endDate)
    {
        container.Column(column =>
        {
            column.Item().Text("CashPilot")
                .FontSize(24)
                .Bold()
                .FontColor(Colors.Blue.Darken2);

            column.Item().Text($"Financial Report: {startDate:dd.MM.yyyy} - {endDate:dd.MM.yyyy}")
                .FontSize(14)
                .FontColor(Colors.Grey.Darken1);

            column.Item().PaddingTop(10).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
        });
    }

    private static void ComposeContent(
        IContainer container,
        List<TransactionDto> transactions,
        decimal totalIncome,
        decimal totalExpenses,
        decimal netAmount,
        List<CategorySummary> expensesByCategory,
        List<CategorySummary> incomeByCategory,
        ReportSettings settings)
    {
        container.PaddingTop(20).Column(column =>
        {
            if (settings.IncludeSummary)
            {
                // Summary section
                column.Item().Text("Summary").FontSize(16).Bold();
                column.Item().PaddingTop(10).Row(row =>
                {
                    row.RelativeItem().Background(Colors.Green.Lighten4).Padding(15).Column(col =>
                    {
                        col.Item().Text("Total Income").FontSize(12).FontColor(Colors.Grey.Darken1);
                        col.Item().Text($"{totalIncome:N2} EUR").FontSize(18).Bold().FontColor(Colors.Green.Darken2);
                    });

                    row.ConstantItem(10);

                    row.RelativeItem().Background(Colors.Red.Lighten4).Padding(15).Column(col =>
                    {
                        col.Item().Text("Total Expenses").FontSize(12).FontColor(Colors.Grey.Darken1);
                        col.Item().Text($"{totalExpenses:N2} EUR").FontSize(18).Bold().FontColor(Colors.Red.Darken2);
                    });

                    row.ConstantItem(10);

                    row.RelativeItem().Background(netAmount >= 0 ? Colors.Blue.Lighten4 : Colors.Orange.Lighten4).Padding(15).Column(col =>
                    {
                        col.Item().Text("Net Amount").FontSize(12).FontColor(Colors.Grey.Darken1);
                        col.Item().Text($"{netAmount:N2} EUR").FontSize(18).Bold()
                            .FontColor(netAmount >= 0 ? Colors.Blue.Darken2 : Colors.Orange.Darken2);
                    });
                });
            }

            // Expenses by category
            if (expensesByCategory.Any())
            {
                column.Item().PaddingTop(30).Text("Expenses by Category").FontSize(16).Bold();
                column.Item().PaddingTop(10).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3);
                        columns.RelativeColumn(1);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Category").Bold();
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).AlignRight().Text("Amount").Bold();
                    });

                    foreach (var item in expensesByCategory)
                    {
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Padding(5).Text(item.Category);
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Padding(5).AlignRight()
                            .Text($"{item.Amount:N2} EUR");
                    }
                });
            }

            // Income by category
            if (incomeByCategory.Any())
            {
                column.Item().PaddingTop(30).Text("Income by Category").FontSize(16).Bold();
                column.Item().PaddingTop(10).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3);
                        columns.RelativeColumn(1);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Category").Bold();
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).AlignRight().Text("Amount").Bold();
                    });

                    foreach (var item in incomeByCategory)
                    {
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Padding(5).Text(item.Category);
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Padding(5).AlignRight()
                            .Text($"{item.Amount:N2} EUR");
                    }
                });
            }

            // Transactions list
            if (settings.IncludeDetails)
            {
                column.Item().PaddingTop(30).Text("All Transactions").FontSize(16).Bold();
                column.Item().PaddingTop(10).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(80);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(1);
                        columns.ConstantColumn(80);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Date").Bold();
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Description").Bold();
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Category").Bold();
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).AlignRight().Text("Amount").Bold();
                    });

                    foreach (var t in transactions.Take(100)) // Limit to 100 transactions
                    {
                        var isIncome = t.Type == TransactionType.Income;

                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Padding(5)
                            .Text(t.TransactionDate.ToString("dd.MM.yyyy"));
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Padding(5)
                            .Text(t.Description ?? "-");
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Padding(5)
                            .Text(t.CategoryName ?? "-");
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Padding(5).AlignRight()
                            .Text($"{(isIncome ? "+" : "-")}{t.Amount:N2} {t.OriginalCurrency}")
                            .FontColor(isIncome ? Colors.Green.Darken2 : Colors.Red.Darken2);
                    }

                    if (transactions.Count > 100)
                    {
                        table.Cell().ColumnSpan(4).Padding(5).AlignCenter()
                            .Text($"... and {transactions.Count - 100} more transactions")
                            .FontColor(Colors.Grey.Darken1);
                    }
                });
            }
        });
    }

    private static void ComposeFooter(IContainer container)
    {
        container.Column(column =>
        {
            column.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
            column.Item().PaddingTop(10).Row(row =>
            {
                row.RelativeItem().Text($"Generated: {DateTime.Now:dd.MM.yyyy HH:mm}")
                    .FontSize(8)
                    .FontColor(Colors.Grey.Darken1);

                row.RelativeItem().AlignRight().Text(text =>
                {
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        });
    }
}
