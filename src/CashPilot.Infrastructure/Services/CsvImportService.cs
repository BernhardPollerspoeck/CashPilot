using System.Globalization;
using CashPilot.Application.DTOs;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Entities;
using CashPilot.Domain.Enums;
using CashPilot.Infrastructure.Data;

namespace CashPilot.Infrastructure.Services;

public class CsvImportService : ICsvImportService
{
    private readonly IUserDbContextFactory _dbContextFactory;
    private readonly ICurrentUserService _currentUserService;
    private readonly ICategoryService _categoryService;

    public CsvImportService(
        IUserDbContextFactory dbContextFactory,
        ICurrentUserService currentUserService,
        ICategoryService categoryService)
    {
        _dbContextFactory = dbContextFactory;
        _currentUserService = currentUserService;
        _categoryService = categoryService;
    }

    public async Task<CsvPreviewResult> PreviewAsync(Stream csvStream, CsvImportSettings settings, CancellationToken cancellationToken = default)
    {
        var result = new CsvPreviewResult();
        var rows = new List<string[]>();
        var headers = new List<string>();

        using var reader = new StreamReader(csvStream);
        var lineCount = 0;

        while (!reader.EndOfStream && lineCount < 10)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var values = ParseCsvLine(line, settings.Delimiter);

            if (lineCount == 0 && settings.HasHeader)
            {
                headers.AddRange(values);
            }
            else
            {
                rows.Add(values);
            }
            lineCount++;
        }

        // Count total rows
        while (!reader.EndOfStream)
        {
            await reader.ReadLineAsync(cancellationToken);
            lineCount++;
        }

        return result with
        {
            Headers = headers,
            Rows = rows,
            TotalRows = lineCount - (settings.HasHeader ? 1 : 0)
        };
    }

    public async Task<CsvImportResult> ImportAsync(Stream csvStream, CsvImportSettings settings, CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();
        var importedCount = 0;
        var errorCount = 0;

        var userId = _currentUserService.UserId;

        if (!userId.HasValue)
        {
            return new CsvImportResult { Errors = ["User not authenticated"], ErrorCount = 1 };
        }

        var dbContext = _dbContextFactory.CreateDbContext(userId.Value);
        if (dbContext is not UserDbContext userDbContext)
        {
            return new CsvImportResult { Errors = ["Database context error"], ErrorCount = 1 };
        }

        await using (userDbContext)
        {
            var categories = await _categoryService.GetAllAsync();

            using var reader = new StreamReader(csvStream);

            // Skip header if present
            if (settings.HasHeader && !reader.EndOfStream)
            {
                await reader.ReadLineAsync(cancellationToken);
            }

            int lineNumber = settings.HasHeader ? 1 : 0;
            while (!reader.EndOfStream)
            {
                lineNumber++;
                var line = await reader.ReadLineAsync(cancellationToken);

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                try
                {
                    var values = ParseCsvLine(line, settings.Delimiter);
                    var transaction = ParseTransaction(values, settings, categories, userId.Value);

                    if (transaction != null)
                    {
                        userDbContext.Transactions.Add(transaction);
                        importedCount++;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"Line {lineNumber}: {ex.Message}");
                    errorCount++;
                }
            }

            if (importedCount > 0)
            {
                await userDbContext.SaveChangesAsync(cancellationToken);
            }
        }

        return new CsvImportResult
        {
            ImportedCount = importedCount,
            ErrorCount = errorCount,
            Errors = errors
        };
    }

    private static string[] ParseCsvLine(string line, char delimiter)
    {
        var values = new List<string>();
        var inQuotes = false;
        var currentValue = "";

        foreach (var c in line)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (c == delimiter && !inQuotes)
            {
                values.Add(currentValue.Trim());
                currentValue = "";
            }
            else
            {
                currentValue += c;
            }
        }
        values.Add(currentValue.Trim());

        return values.ToArray();
    }

    private static Transaction? ParseTransaction(string[] values, CsvImportSettings settings, List<CategoryDto> categories, Guid userId)
    {
        var mapping = settings.ColumnMapping;

        // Parse date
        var dateStr = GetValue(values, mapping, "date");
        if (!TryParseDate(dateStr, settings.DateFormat, out var date))
        {
            throw new FormatException($"Invalid date format: {dateStr}");
        }

        // Parse amount
        var amountStr = GetValue(values, mapping, "amount");
        if (!TryParseDecimal(amountStr, settings.DecimalSeparator, out var amount))
        {
            throw new FormatException($"Invalid amount format: {amountStr}");
        }

        // Parse type
        var typeStr = GetValue(values, mapping, "type");
        var type = ParseTransactionType(typeStr, amount);

        // Handle negative amounts as expenses
        if (amount < 0)
        {
            amount = Math.Abs(amount);
            type = TransactionType.Expense;
        }

        // Parse optional fields
        var currency = GetValue(values, mapping, "currency");
        if (string.IsNullOrWhiteSpace(currency))
            currency = "EUR";

        var description = GetValue(values, mapping, "description");
        var categoryName = GetValue(values, mapping, "category");

        // Find category
        Guid? categoryId = null;
        if (!string.IsNullOrWhiteSpace(categoryName))
        {
            var expectedCategoryType = type == TransactionType.Income ? CategoryType.Income : CategoryType.Expense;
            var category = categories.FirstOrDefault(c =>
                c.Name.Equals(categoryName, StringComparison.OrdinalIgnoreCase) &&
                c.Type == expectedCategoryType);
            categoryId = category?.Id;
        }

        return new Transaction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TransactionDate = date,
            Amount = amount,
            OriginalAmount = amount,
            OriginalCurrency = currency.ToUpperInvariant(),
            ExchangeRate = 1m,
            ExchangeRateEstimated = false,
            Type = type,
            Description = description,
            CategoryId = categoryId,
            CreatedAt = DateTime.UtcNow
        };
    }

    private static string GetValue(string[] values, Dictionary<string, int> columnMap, string key)
    {
        if (columnMap.TryGetValue(key, out var index) && index < values.Length)
        {
            return values[index].Trim().Trim('"');
        }
        return "";
    }

    private static bool TryParseDate(string value, string format, out DateOnly date)
    {
        date = default;

        if (DateOnly.TryParseExact(value, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;

        string[] formats = [
            "dd.MM.yyyy",
            "yyyy-MM-dd",
            "dd/MM/yyyy",
            "MM/dd/yyyy",
            "dd-MM-yyyy"
        ];

        foreach (var f in formats)
        {
            if (DateOnly.TryParseExact(value, f, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
                return true;
        }

        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            date = DateOnly.FromDateTime(dt);
            return true;
        }

        return false;
    }

    private static bool TryParseDecimal(string value, string decimalSeparator, out decimal result)
    {
        result = 0;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        // Remove currency symbols and spaces
        value = value.Replace("€", "").Replace("$", "").Replace("£", "").Trim();

        // Replace decimal separator
        if (decimalSeparator == ",")
        {
            value = value.Replace(".", "").Replace(",", ".");
        }
        else
        {
            value = value.Replace(",", "");
        }

        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result);
    }

    private static TransactionType ParseTransactionType(string value, decimal amount)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return amount >= 0 ? TransactionType.Income : TransactionType.Expense;
        }

        value = value.ToLowerInvariant().Trim();

        if (value is "income" or "einnahme" or "einnahmen" or "gutschrift" or "haben" or "+")
            return TransactionType.Income;

        if (value is "expense" or "ausgabe" or "ausgaben" or "lastschrift" or "soll" or "-")
            return TransactionType.Expense;

        // Default based on amount
        return amount >= 0 ? TransactionType.Income : TransactionType.Expense;
    }
}
