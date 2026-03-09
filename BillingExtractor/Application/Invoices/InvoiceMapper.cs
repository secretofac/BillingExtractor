using BillingExtractor.Application.Invoices.Dtos;
using BillingExtractor.Domain.Invoices;

namespace BillingExtractor.Application.Invoices;

internal static class InvoiceMapper
{
    public static ProcessedInvoiceDto ToDto(ProcessedInvoice invoice)
    {
        return new ProcessedInvoiceDto
        {
            Id = invoice.Id,
            OriginalFileName = invoice.OriginalFileName,
            StoredFileName = invoice.StoredFileName,
            ProcessedAtUtc = invoice.ProcessedAtUtc,
            InvoiceNumber = invoice.InvoiceNumber,
            InvoiceDate = invoice.InvoiceDate,
            VendorName = invoice.VendorName,
            TotalAmount = invoice.TotalAmount,
            ComputedLineItemTotal = invoice.ComputedLineItemTotal,
            LineItems = invoice.LineItems.Select(x => new InvoiceLineItemDto
            {
                Description = x.Description,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                LineTotal = x.LineTotal
            }).ToList(),
            DuplicateOfInvoiceId = invoice.DuplicateOfInvoiceId,
            ValidationWarnings = invoice.ValidationWarnings.ToList(),
            RawLlmResponse = invoice.RawLlmResponse
        };
    }
}
