namespace CashPilot.Application.Interfaces;

public interface IUserDbContextFactory
{
    IUserDbContext CreateDbContext(Guid userId);
    Task EnsureDatabaseCreatedAsync(Guid userId, CancellationToken cancellationToken = default);
    IEnumerable<Guid> GetAllUserIds();
}
