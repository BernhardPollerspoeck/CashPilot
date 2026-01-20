namespace CashPilot.Application.Interfaces;

public interface IDataExportService
{
    Task<byte[]> ExportDatabaseAsync(CancellationToken cancellationToken = default);
    Task<string> ExportAsJsonAsync(CancellationToken cancellationToken = default);
}
