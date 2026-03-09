using BillingExtractor.Domain.Invoices;

namespace BillingExtractor.Application.Invoices.Contracts;

public interface IInvoiceExtractionGateway
{
    Task<InvoiceExtraction> ExtractAsync(
        IReadOnlyList<StoredInvoiceImage> images,
        CancellationToken cancellationToken);
}
