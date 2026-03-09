using System.Text.Json;
using BillingExtractor.Application.Invoices.Contracts;
using BillingExtractor.Domain.Invoices;

namespace BillingExtractor.Infrastructure.Persistence;

public sealed class FileJsonInvoiceRepository : IInvoiceRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly string _dataFilePath;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public FileJsonInvoiceRepository(IWebHostEnvironment environment)
    {
        var dataDirectory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDirectory);
        _dataFilePath = Path.Combine(dataDirectory, "processed-invoices.json");
    }

    public async Task<IReadOnlyList<ProcessedInvoice>> GetInvoicesAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            return await ReadInvoicesUnsafeAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<ProcessedInvoice?> FindDuplicateByInvoiceNumberAsync(
        string invoiceNumber,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(invoiceNumber))
        {
            return null;
        }

        var normalizedInvoiceNumber = invoiceNumber.Trim();
        var invoices = await GetInvoicesAsync(cancellationToken);
        return invoices.FirstOrDefault(x =>
            string.Equals(x.InvoiceNumber.Trim(), normalizedInvoiceNumber, StringComparison.OrdinalIgnoreCase));
    }

    public async Task SaveInvoiceAsync(ProcessedInvoice invoice, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var invoices = (await ReadInvoicesUnsafeAsync(cancellationToken)).ToList();
            invoices.Add(invoice);

            await using var stream = File.Create(_dataFilePath);
            await JsonSerializer.SerializeAsync(stream, invoices, JsonOptions, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task UpdateInvoiceAsync(ProcessedInvoice invoice, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var invoices = (await ReadInvoicesUnsafeAsync(cancellationToken)).ToList();
            var index = invoices.FindIndex(x => x.Id == invoice.Id);
            if (index >= 0)
            {
                invoices[index] = invoice;
            }
            else
            {
                invoices.Add(invoice);
            }

            await using var stream = File.Create(_dataFilePath);
            await JsonSerializer.SerializeAsync(stream, invoices, JsonOptions, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IReadOnlyList<ProcessedInvoice>> ReadInvoicesUnsafeAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_dataFilePath))
        {
            return [];
        }

        var fileInfo = new FileInfo(_dataFilePath);
        if (fileInfo.Length == 0)
        {
            return [];
        }

        try
        {
            await using var stream = File.OpenRead(_dataFilePath);
            var invoices = await JsonSerializer.DeserializeAsync<List<ProcessedInvoice>>(stream, JsonOptions, cancellationToken);
            return invoices ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
