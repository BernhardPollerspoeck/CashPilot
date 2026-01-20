namespace CashPilot.Application.DTOs;

public class CsvImportResultDto
{
    public int SuccessCount { get; set; }
    public List<string> Errors { get; set; } = [];
}
