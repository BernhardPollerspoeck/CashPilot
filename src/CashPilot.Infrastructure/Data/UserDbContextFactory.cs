using CashPilot.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CashPilot.Infrastructure.Data;

public class UserDbContextFactory : IUserDbContextFactory
{
    private readonly string _dataDirectory;

    public UserDbContextFactory(string dataDirectory)
    {
        _dataDirectory = dataDirectory;
        Directory.CreateDirectory(_dataDirectory);
    }

    public IUserDbContext CreateDbContext(Guid userId)
    {
        var options = CreateOptions(userId);
        return new UserDbContext(options, userId);
    }

    public async Task EnsureDatabaseCreatedAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var options = CreateOptions(userId);
        await using var context = new UserDbContext(options, userId);
        await context.Database.MigrateAsync(cancellationToken);
    }

    public IEnumerable<Guid> GetAllUserIds()
    {
        if (!Directory.Exists(_dataDirectory))
            yield break;

        foreach (var file in Directory.GetFiles(_dataDirectory, "*.db"))
        {
            var fileName = Path.GetFileNameWithoutExtension(file);
            if (Guid.TryParse(fileName, out var userId))
                yield return userId;
        }
    }

    private DbContextOptions<UserDbContext> CreateOptions(Guid userId)
    {
        var dbPath = Path.Combine(_dataDirectory, $"{userId}.db");
        var builder = new DbContextOptionsBuilder<UserDbContext>();
        builder.UseSqlite($"Data Source={dbPath}");
        return builder.Options;
    }
}
