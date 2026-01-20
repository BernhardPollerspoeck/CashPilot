using CashPilot.Application.DTOs;

namespace CashPilot.Application.Interfaces;

public interface IPdfReportService
{
    Task<byte[]> GenerateReportAsync(ReportSettings settings, CancellationToken cancellationToken = default);
}

public record ReportSettings
{
    public DateOnly FromDate { get; init; }
    public DateOnly ToDate { get; init; }
    public List<Guid>? CategoryIds { get; init; }
    public bool IncludeSummary { get; init; } = true;
    public bool IncludeDetails { get; init; } = true;
    public bool IncludeCharts { get; init; } = true;
    public string Language { get; init; } = "en";
}
