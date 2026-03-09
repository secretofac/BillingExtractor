namespace BillingExtractor.Application.Invoices.Contracts;

public sealed class StoredInvoiceImage
{
    public string OriginalFileName { get; init; } = string.Empty;

    public string StoredFileName { get; init; } = string.Empty;

    public string StoredFilePath { get; init; } = string.Empty;

    public string? ContentType { get; init; }
}
