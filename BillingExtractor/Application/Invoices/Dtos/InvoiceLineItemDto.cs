namespace BillingExtractor.Application.Invoices.Dtos;

public sealed class InvoiceLineItemDto
{
    public string Description { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal UnitPrice { get; init; }

    public decimal LineTotal { get; init; }
}
