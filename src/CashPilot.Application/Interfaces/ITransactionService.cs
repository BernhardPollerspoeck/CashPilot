using CashPilot.Application.DTOs;

namespace CashPilot.Application.Interfaces;

public interface ITransactionService
{
    Task<TransactionDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<TransactionDto>> GetPagedAsync(TransactionFilter filter, CancellationToken cancellationToken = default);
    Task<TransactionDto> CreateAsync(CreateTransactionDto dto, CancellationToken cancellationToken = default);
    Task<TransactionDto> UpdateAsync(UpdateTransactionDto dto, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeleteBulkAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
    Task UpdateCategoryBulkAsync(IEnumerable<Guid> transactionIds, Guid categoryId, CancellationToken cancellationToken = default);
}
