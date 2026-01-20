using CashPilot.Application.DTOs;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Entities;
using CashPilot.Domain.Enums;
using CashPilot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CashPilot.Infrastructure.Services;

public class InvoiceService : IInvoiceService
{
    private readonly IUserDbContextFactory _dbContextFactory;
    private readonly ICurrentUserService _currentUserService;
    private readonly IExchangeRateService _exchangeRateService;

    public InvoiceService(
        IUserDbContextFactory dbContextFactory,
        ICurrentUserService currentUserService,
        IExchangeRateService exchangeRateService)
    {
        _dbContextFactory = dbContextFactory;
        _currentUserService = currentUserService;
        _exchangeRateService = exchangeRateService;
    }

    private UserDbContext GetContext()
    {
        if (!_currentUserService.UserId.HasValue)
            throw new InvalidOperationException("User not authenticated");
        return (UserDbContext)_dbContextFactory.CreateDbContext(_currentUserService.UserId.Value);
    }

    public async Task<List<InvoiceDto>> GetAllAsync(InvoiceStatus? status = null, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var query = context.Invoices
            .Include(i => i.Payments)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(i => i.Status == status.Value);

        var invoices = await query
            .OrderByDescending(i => i.IssueDate)
            .ToListAsync(cancellationToken);

        return invoices.Select(MapToDto).ToList();
    }

    public async Task<InvoiceDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var invoice = await context.Invoices
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

        return invoice == null ? null : MapToDto(invoice);
    }

    public async Task<InvoiceDto> CreateAsync(CreateInvoiceDto dto, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var userId = _currentUserService.UserId!.Value;

        var rateResult = await _exchangeRateService.GetExchangeRateAsync(dto.Currency, "EUR", dto.IssueDate, cancellationToken);

        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            InvoiceNumber = dto.InvoiceNumber,
            CustomerName = dto.CustomerName,
            Amount = dto.Amount,
            Currency = dto.Currency,
            AmountEur = dto.Amount * rateResult.Rate,
            ExchangeRate = rateResult.Rate,
            IssueDate = dto.IssueDate,
            DueDate = dto.DueDate,
            Status = InvoiceStatus.Open,
            Notes = dto.Notes,
            CreatedAt = DateTime.UtcNow
        };

        context.Invoices.Add(invoice);
        await context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(invoice.Id, cancellationToken) ?? throw new InvalidOperationException("Failed to create invoice");
    }

    public async Task<InvoiceDto> UpdateAsync(Guid id, CreateInvoiceDto dto, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var invoice = await context.Invoices.FindAsync([id], cancellationToken)
            ?? throw new InvalidOperationException("Invoice not found");

        var rateResult = await _exchangeRateService.GetExchangeRateAsync(dto.Currency, "EUR", dto.IssueDate, cancellationToken);

        invoice.InvoiceNumber = dto.InvoiceNumber;
        invoice.CustomerName = dto.CustomerName;
        invoice.Amount = dto.Amount;
        invoice.Currency = dto.Currency;
        invoice.AmountEur = dto.Amount * rateResult.Rate;
        invoice.ExchangeRate = rateResult.Rate;
        invoice.IssueDate = dto.IssueDate;
        invoice.DueDate = dto.DueDate;
        invoice.Notes = dto.Notes;

        await context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(invoice.Id, cancellationToken) ?? throw new InvalidOperationException("Failed to update invoice");
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var invoice = await context.Invoices.FindAsync([id], cancellationToken);
        if (invoice != null)
        {
            context.Invoices.Remove(invoice);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<InvoicePaymentDto> AddPaymentAsync(CreateInvoicePaymentDto dto, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var userId = _currentUserService.UserId!.Value;

        var invoice = await context.Invoices
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.Id == dto.InvoiceId, cancellationToken)
            ?? throw new InvalidOperationException("Invoice not found");

        var rateResult = await _exchangeRateService.GetExchangeRateAsync(dto.Currency, "EUR", dto.PaymentDate, cancellationToken);
        var amountEur = dto.Amount * rateResult.Rate;

        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Type = TransactionType.Income,
            IncomeType = Domain.Enums.IncomeType.InvoicePayment,
            OriginalAmount = dto.Amount,
            OriginalCurrency = dto.Currency,
            Amount = amountEur,
            ExchangeRate = rateResult.Rate,
            ExchangeRateEstimated = rateResult.IsEstimated,
            TransactionDate = dto.PaymentDate,
            Description = $"Payment for Invoice {invoice.InvoiceNumber}",
            InvoiceId = invoice.Id,
            CreatedAt = DateTime.UtcNow
        };

        var payment = new InvoicePayment
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoice.Id,
            Amount = dto.Amount,
            Currency = dto.Currency,
            AmountEur = amountEur,
            ExchangeRate = rateResult.Rate,
            PaymentDate = dto.PaymentDate,
            TransactionId = transaction.Id,
            CreatedAt = DateTime.UtcNow
        };

        context.Transactions.Add(transaction);
        context.InvoicePayments.Add(payment);

        var totalPaid = invoice.Payments.Sum(p => p.AmountEur) + amountEur;
        if (totalPaid >= invoice.AmountEur)
            invoice.Status = InvoiceStatus.Paid;
        else if (totalPaid > 0)
            invoice.Status = InvoiceStatus.PartiallyPaid;

        await context.SaveChangesAsync(cancellationToken);

        return new InvoicePaymentDto
        {
            Id = payment.Id,
            Amount = payment.Amount,
            Currency = payment.Currency,
            AmountEur = payment.AmountEur,
            PaymentDate = payment.PaymentDate,
            TransactionId = payment.TransactionId
        };
    }

    public async Task UpdateOverdueStatusesAsync(CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var overdueInvoices = await context.Invoices
            .Where(i => i.Status == InvoiceStatus.Open || i.Status == InvoiceStatus.PartiallyPaid)
            .Where(i => i.DueDate < today)
            .ToListAsync(cancellationToken);

        foreach (var invoice in overdueInvoices)
        {
            invoice.Status = InvoiceStatus.Overdue;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static InvoiceDto MapToDto(Invoice i)
    {
        var paidAmount = i.Payments.Sum(p => p.AmountEur);
        return new InvoiceDto
        {
            Id = i.Id,
            InvoiceNumber = i.InvoiceNumber,
            CustomerName = i.CustomerName,
            Amount = i.Amount,
            Currency = i.Currency,
            AmountEur = i.AmountEur,
            IssueDate = i.IssueDate,
            DueDate = i.DueDate,
            Status = i.Status,
            Notes = i.Notes,
            PaidAmount = paidAmount,
            RemainingAmount = i.AmountEur - paidAmount,
            CreatedAt = i.CreatedAt,
            Payments = i.Payments.Select(p => new InvoicePaymentDto
            {
                Id = p.Id,
                Amount = p.Amount,
                Currency = p.Currency,
                AmountEur = p.AmountEur,
                PaymentDate = p.PaymentDate,
                TransactionId = p.TransactionId
            }).ToList()
        };
    }
}
