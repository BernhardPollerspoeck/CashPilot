using CashPilot.Application.DTOs;

namespace CashPilot.Application.Interfaces;

public interface IDashboardService
{
    Task<DashboardDto> GetDashboardAsync(int trendMonths = 6, CancellationToken cancellationToken = default);
}
