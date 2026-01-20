using CashPilot.Application.DTOs;

namespace CashPilot.Application.Interfaces;

public interface IRecurringTransactionService
{
    Task<List<RecurringTransactionDto>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<RecurringTransactionDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<RecurringTransactionDto> CreateAsync(CreateRecurringTransactionDto dto, CancellationToken cancellationToken = default);
    Task<RecurringTransactionDto> UpdateAsync(Guid id, CreateRecurringTransactionDto dto, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default);
    Task GenerateDueTransactionsAsync(CancellationToken cancellationToken = default);
}
