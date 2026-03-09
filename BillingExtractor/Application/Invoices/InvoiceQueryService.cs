using BillingExtractor.Application.Invoices.Contracts;
using BillingExtractor.Application.Invoices.Dtos;

namespace BillingExtractor.Application.Invoices;

public sealed class InvoiceQueryService
{
    private readonly IInvoiceRepository _repository;

    public InvoiceQueryService(IInvoiceRepository repository)
    {
        _repository = repository;
    }

    public async Task<IReadOnlyList<ProcessedInvoiceDto>> GetInvoicesAsync(CancellationToken cancellationToken)
    {
        var invoices = await _repository.GetInvoicesAsync(cancellationToken);
        return invoices
            .OrderByDescending(x => x.ProcessedAtUtc)
            .Select(InvoiceMapper.ToDto)
            .ToList();
    }
}
