using CashPilot.Application.DTOs;

namespace CashPilot.Application.Interfaces;

public interface ICsvImportService
{
    Task<CsvPreviewResult> PreviewAsync(Stream csvStream, CsvImportSettings settings, CancellationToken cancellationToken = default);
    Task<CsvImportResult> ImportAsync(Stream csvStream, CsvImportSettings settings, CancellationToken cancellationToken = default);
}

public record CsvImportSettings
{
    public char Delimiter { get; init; } = ';';
    public bool HasHeader { get; init; } = true;
    public string DateFormat { get; init; } = "dd.MM.yyyy";
    public string DecimalSeparator { get; init; } = ",";
    public Dictionary<string, int> ColumnMapping { get; init; } = new();
}

public record CsvPreviewResult
{
    public List<string[]> Rows { get; init; } = [];
    public List<string> Headers { get; init; } = [];
    public int TotalRows { get; init; }
    public List<string> Errors { get; init; } = [];
}

public record CsvImportResult
{
    public int ImportedCount { get; init; }
    public int SkippedDuplicates { get; init; }
    public int ErrorCount { get; init; }
    public List<string> Errors { get; init; } = [];
}
