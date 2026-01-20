using CashPilot.Application.DTOs;
using CashPilot.Domain.Enums;

namespace CashPilot.Application.Interfaces;

public interface IInvoiceService
{
    Task<List<InvoiceDto>> GetAllAsync(InvoiceStatus? status = null, CancellationToken cancellationToken = default);
    Task<InvoiceDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InvoiceDto> CreateAsync(CreateInvoiceDto dto, CancellationToken cancellationToken = default);
    Task<InvoiceDto> UpdateAsync(Guid id, CreateInvoiceDto dto, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InvoicePaymentDto> AddPaymentAsync(CreateInvoicePaymentDto dto, CancellationToken cancellationToken = default);
    Task UpdateOverdueStatusesAsync(CancellationToken cancellationToken = default);
}
