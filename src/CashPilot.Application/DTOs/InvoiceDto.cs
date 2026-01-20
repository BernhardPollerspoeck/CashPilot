using CashPilot.Domain.Enums;

namespace CashPilot.Application.DTOs;

public record InvoiceDto
{
    public Guid Id { get; init; }
    public string InvoiceNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "EUR";
    public decimal AmountEur { get; init; }
    public DateOnly IssueDate { get; init; }
    public DateOnly DueDate { get; init; }
    public InvoiceStatus Status { get; init; }
    public string? Notes { get; init; }
    public decimal PaidAmount { get; init; }
    public decimal RemainingAmount { get; init; }
    public DateTime CreatedAt { get; init; }
    public List<InvoicePaymentDto> Payments { get; init; } = [];
}

public record InvoicePaymentDto
{
    public Guid Id { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "EUR";
    public decimal AmountEur { get; init; }
    public DateOnly PaymentDate { get; init; }
    public Guid TransactionId { get; init; }
}

public record CreateInvoiceDto
{
    public required string InvoiceNumber { get; init; }
    public required string CustomerName { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "EUR";
    public DateOnly IssueDate { get; init; }
    public DateOnly DueDate { get; init; }
    public string? Notes { get; init; }
}

public record CreateInvoicePaymentDto
{
    public Guid InvoiceId { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "EUR";
    public DateOnly PaymentDate { get; init; }
}
