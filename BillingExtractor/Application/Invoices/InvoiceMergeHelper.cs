using BillingExtractor.Domain.Invoices;

namespace BillingExtractor.Application.Invoices;

internal static class InvoiceMergeHelper
{
    /// <summary>
    /// Returns true when the incoming line items contain at least one item
    /// not already present in the existing invoice (matched by description, case-insensitive).
    /// </summary>
    public static bool HasNewLineItems(
        ProcessedInvoice existing,
        IReadOnlyList<InvoiceLineItem> incomingItems)
    {
        if (incomingItems.Count == 0)
        {
            return false;
        }

        var existingDescriptions = existing.LineItems
            .Select(x => x.Description.Trim().ToLowerInvariant())
            .ToHashSet();

        return incomingItems.Any(x =>
            !existingDescriptions.Contains(x.Description.Trim().ToLowerInvariant()));
    }

    /// <summary>
    /// Appends new line items from the extraction into the existing invoice and
    /// recalculates totals. The existing invoice's Id and ProcessedAtUtc are preserved.
    /// </summary>
    public static ProcessedInvoice MergeInto(
        ProcessedInvoice existing,
        InvoiceExtraction extraction)
    {
        var existingDescriptions = existing.LineItems
            .Select(x => x.Description.Trim().ToLowerInvariant())
            .ToHashSet();

        var newItems = extraction.LineItems
            .Where(x => !existingDescriptions.Contains(x.Description.Trim().ToLowerInvariant()))
            .ToList();

        var mergedLineItems = existing.LineItems.Concat(newItems).ToList();
        var computedLineItemTotal = mergedLineItems.Sum(x => x.LineTotal);

        var totalAmount = extraction.TotalAmount > 0 ? extraction.TotalAmount : existing.TotalAmount;
        var amountMismatch = Math.Abs(computedLineItemTotal - totalAmount) > 0.01m;

        var warnings = new List<string>();
        if (amountMismatch)
        {
            warnings.Add(
                $"Line item sum ({computedLineItemTotal:F2}) does not match stated total ({totalAmount:F2}).");
        }

        return new ProcessedInvoice
        {
            Id = existing.Id,
            OriginalFileName = existing.OriginalFileName,
            StoredFileName = existing.StoredFileName,
            ProcessedAtUtc = existing.ProcessedAtUtc,
            InvoiceNumber = existing.InvoiceNumber,
            InvoiceDate = existing.InvoiceDate,
            VendorName = existing.VendorName,
            TotalAmount = totalAmount,
            ComputedLineItemTotal = computedLineItemTotal,
            LineItems = mergedLineItems,
            DuplicateOfInvoiceId = null,
            ValidationWarnings = warnings,
            RawLlmResponse = extraction.RawJson
        };
    }
}
