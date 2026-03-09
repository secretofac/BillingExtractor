using BillingExtractor.Application.Invoices.Contracts;
using BillingExtractor.Application.Invoices.Dtos;
using BillingExtractor.Domain.Invoices;

namespace BillingExtractor.Application.Invoices;

public sealed class InvoiceProcessingService
{
    private readonly IInvoiceExtractionGateway _extractor;
    private readonly IInvoiceRepository _repository;

    public InvoiceProcessingService(
        IInvoiceExtractionGateway extractor,
        IInvoiceRepository repository)
    {
        _extractor = extractor;
        _repository = repository;
    }

    public async Task<ProcessedInvoiceDto> ProcessAsync(
        IReadOnlyList<StoredInvoiceImage> storedImages,
        CancellationToken cancellationToken)
    {
        if (storedImages.Count == 0)
        {
            throw new InvalidOperationException("At least one invoice image is required.");
        }

        var extraction = await _extractor.ExtractAsync(storedImages, cancellationToken);
        var existing = await _repository.FindDuplicateByInvoiceNumberAsync(
            extraction.InvoiceNumber,
            cancellationToken);

        ProcessedInvoice processedInvoice;

        if (existing is not null && InvoiceMergeHelper.HasNewLineItems(existing, extraction.LineItems))
        {
            processedInvoice = InvoiceMergeHelper.MergeInto(existing, extraction);
            await _repository.UpdateInvoiceAsync(processedInvoice, cancellationToken);
        }
        else
        {
            var computedLineItemTotal = extraction.LineItems.Sum(x => x.LineTotal);
            var amountMismatch = Math.Abs(computedLineItemTotal - extraction.TotalAmount) > 0.01m;

            var warnings = new List<string>();
            if (existing is not null)
            {
                warnings.Add(
                    $"Duplicate invoice number detected. Previously processed on {existing.ProcessedAtUtc:yyyy-MM-dd HH:mm:ss} UTC.");
            }

            if (amountMismatch)
            {
                warnings.Add(
                    $"Line item sum ({computedLineItemTotal:F2}) does not match stated total ({extraction.TotalAmount:F2}).");
            }

            processedInvoice = new ProcessedInvoice
            {
                Id = Guid.NewGuid(),
                OriginalFileName = string.Join(", ", storedImages.Select(x => x.OriginalFileName)),
                StoredFileName = string.Join(", ", storedImages.Select(x => x.StoredFileName)),
                ProcessedAtUtc = DateTime.UtcNow,
                InvoiceNumber = extraction.InvoiceNumber,
                InvoiceDate = extraction.InvoiceDate,
                VendorName = extraction.VendorName,
                TotalAmount = extraction.TotalAmount,
                ComputedLineItemTotal = computedLineItemTotal,
                LineItems = extraction.LineItems.ToList(),
                DuplicateOfInvoiceId = existing?.Id,
                ValidationWarnings = warnings,
                RawLlmResponse = extraction.RawJson
            };

            await _repository.SaveInvoiceAsync(processedInvoice, cancellationToken);
        }

        return InvoiceMapper.ToDto(processedInvoice);
    }
}
