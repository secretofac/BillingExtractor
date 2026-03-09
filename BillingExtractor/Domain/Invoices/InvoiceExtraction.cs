namespace BillingExtractor.Domain.Invoices;

public sealed class InvoiceExtraction
{
    public string InvoiceNumber { get; init; } = string.Empty;

    public string InvoiceDate { get; init; } = string.Empty;

    public string VendorName { get; init; } = string.Empty;

    /// <summary>Grand total taken from the payment summary section of the invoice.</summary>
    public decimal TotalAmount { get; init; }

    /// <summary>Product/service line items only. Payment summary rows are excluded.</summary>
    public IReadOnlyList<InvoiceLineItem> LineItems { get; init; } = [];

    public string RawJson { get; init; } = string.Empty;
}
