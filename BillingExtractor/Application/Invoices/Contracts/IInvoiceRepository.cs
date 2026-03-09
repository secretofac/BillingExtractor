using BillingExtractor.Domain.Invoices;

namespace BillingExtractor.Application.Invoices.Contracts;

public interface IInvoiceRepository
{
    Task<IReadOnlyList<ProcessedInvoice>> GetInvoicesAsync(CancellationToken cancellationToken);

    Task<ProcessedInvoice?> FindDuplicateByInvoiceNumberAsync(string invoiceNumber, CancellationToken cancellationToken);

    Task SaveInvoiceAsync(ProcessedInvoice invoice, CancellationToken cancellationToken);

    Task UpdateInvoiceAsync(ProcessedInvoice invoice, CancellationToken cancellationToken);
}
