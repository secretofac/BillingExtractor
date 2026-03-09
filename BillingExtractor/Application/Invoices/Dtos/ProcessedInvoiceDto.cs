namespace BillingExtractor.Application.Invoices.Dtos;

public sealed class ProcessedInvoiceDto
{
    public Guid Id { get; init; }

    public string OriginalFileName { get; init; } = string.Empty;

    public string StoredFileName { get; init; } = string.Empty;

    public DateTime ProcessedAtUtc { get; init; }

    public string InvoiceNumber { get; init; } = string.Empty;

    public string InvoiceDate { get; init; } = string.Empty;

    public string VendorName { get; init; } = string.Empty;

    public decimal TotalAmount { get; init; }

    public decimal ComputedLineItemTotal { get; init; }

    public IReadOnlyList<InvoiceLineItemDto> LineItems { get; init; } = [];

    public Guid? DuplicateOfInvoiceId { get; init; }

    public IReadOnlyList<string> ValidationWarnings { get; init; } = [];

    public string RawLlmResponse { get; init; } = string.Empty;
}
