using CashPilot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CashPilot.Application.Interfaces;

public interface IUserDbContext
{
    DbSet<Category> Categories { get; }
    DbSet<Transaction> Transactions { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<InvoicePayment> InvoicePayments { get; }
    DbSet<ExchangeRateCache> ExchangeRateCache { get; }
    DbSet<PendingExchangeRateUpdate> PendingExchangeRateUpdates { get; }
    DbSet<RecurringTransaction> RecurringTransactions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
