namespace BillingExtractor.Domain.Invoices;

public sealed class InvoiceLineItem
{
    public string Description { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal UnitPrice { get; init; }

    public decimal LineTotal { get; init; }
}
