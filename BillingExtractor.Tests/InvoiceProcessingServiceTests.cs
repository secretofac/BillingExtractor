using BillingExtractor.Application.Invoices;
using BillingExtractor.Application.Invoices.Contracts;
using BillingExtractor.Domain.Invoices;
using Xunit;

namespace BillingExtractor.Tests;

public sealed class InvoiceProcessingServiceTests
{
    [Fact]
    public async Task ProcessAsync_AddsDuplicateWarning_WhenInvoiceNumberAlreadyExists()
    {
        var existingInvoiceId = Guid.NewGuid();
        var existingInvoice = new ProcessedInvoice
        {
            Id = existingInvoiceId,
            InvoiceNumber = "INV-001",
            ProcessedAtUtc = DateTime.UtcNow.AddDays(-1),
            LineItems =
            [
                new InvoiceLineItem
                {
                    Description = "Item",
                    Quantity = 1,
                    UnitPrice = 10m,
                    LineTotal = 10m
                }
            ]
        };

        var repository = new FakeInvoiceRepository([existingInvoice]);
        var extractor = new FakeInvoiceExtractionGateway(new InvoiceExtraction
        {
            InvoiceNumber = "INV-001",
            InvoiceDate = "2026-03-09",
            VendorName = "Contoso",
            TotalAmount = 10m,
            LineItems =
            [
                new InvoiceLineItem
                {
                    Description = "Item",
                    Quantity = 1,
                    UnitPrice = 10m,
                    LineTotal = 10m
                }
            ],
            RawJson = "{}"
        });
        var service = new InvoiceProcessingService(extractor, repository);

        var result = await service.ProcessAsync(CreateStoredImageInput(), CancellationToken.None);

        Assert.Equal(existingInvoiceId, result.DuplicateOfInvoiceId);
        Assert.Contains(result.ValidationWarnings, x => x.Contains("Duplicate invoice number detected.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProcessAsync_AddsAmountMismatchWarning_WhenLineItemTotalDiffers()
    {
        var repository = new FakeInvoiceRepository([]);
        var extractor = new FakeInvoiceExtractionGateway(new InvoiceExtraction
        {
            InvoiceNumber = "INV-100",
            InvoiceDate = "2026-03-09",
            VendorName = "Northwind",
            TotalAmount = 150m,
            LineItems =
            [
                new InvoiceLineItem
                {
                    Description = "Item A",
                    Quantity = 1,
                    UnitPrice = 100m,
                    LineTotal = 100m
                }
            ],
            RawJson = "{}"
        });
        var service = new InvoiceProcessingService(extractor, repository);

        var result = await service.ProcessAsync(CreateStoredImageInput(), CancellationToken.None);

        Assert.Contains(result.ValidationWarnings, x => x.Contains("Line item sum", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProcessAsync_PersistsProcessedInvoice()
    {
        var repository = new FakeInvoiceRepository([]);
        var extractor = new FakeInvoiceExtractionGateway(new InvoiceExtraction
        {
            InvoiceNumber = "INV-200",
            InvoiceDate = "2026-03-09",
            VendorName = "Tailspin",
            TotalAmount = 50m,
            LineItems =
            [
                new InvoiceLineItem
                {
                    Description = "Service",
                    Quantity = 1,
                    UnitPrice = 50m,
                    LineTotal = 50m
                }
            ],
            RawJson = "{}"
        });
        var service = new InvoiceProcessingService(extractor, repository);

        var result = await service.ProcessAsync(CreateStoredImageInput(), CancellationToken.None);

        var stored = await repository.GetInvoicesAsync(CancellationToken.None);
        Assert.Single(stored);
        Assert.Equal(result.Id, stored[0].Id);
    }

    private static IReadOnlyList<StoredInvoiceImage> CreateStoredImageInput()
    {
        return
        [
            new StoredInvoiceImage
            {
                OriginalFileName = "invoice.png",
                StoredFileName = "invoice-stored.png",
                StoredFilePath = "App_Data/uploads/invoice-stored.png",
                ContentType = "image/png"
            }
        ];
    }

    private sealed class FakeInvoiceRepository : IInvoiceRepository
    {
        private readonly List<ProcessedInvoice> _invoices;

        public FakeInvoiceRepository(IEnumerable<ProcessedInvoice> seed)
        {
            _invoices = seed.ToList();
        }

        public Task<IReadOnlyList<ProcessedInvoice>> GetInvoicesAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ProcessedInvoice>>(_invoices.ToList());
        }

        public Task<ProcessedInvoice?> FindDuplicateByInvoiceNumberAsync(string invoiceNumber, CancellationToken cancellationToken)
        {
            var duplicate = _invoices.FirstOrDefault(x =>
                string.Equals(x.InvoiceNumber, invoiceNumber, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(duplicate);
        }

        public Task SaveInvoiceAsync(ProcessedInvoice invoice, CancellationToken cancellationToken)
        {
            _invoices.Add(invoice);
            return Task.CompletedTask;
        }

        public Task UpdateInvoiceAsync(ProcessedInvoice invoice, CancellationToken cancellationToken)
        {
            var index = _invoices.FindIndex(x => x.Id == invoice.Id);
            if (index >= 0)
            {
                _invoices[index] = invoice;
            }
            else
            {
                _invoices.Add(invoice);
            }
            return Task.CompletedTask;
        }
    }

    private sealed class FakeInvoiceExtractionGateway : IInvoiceExtractionGateway
    {
        private readonly InvoiceExtraction _invoiceExtraction;

        public FakeInvoiceExtractionGateway(InvoiceExtraction invoiceExtraction)
        {
            _invoiceExtraction = invoiceExtraction;
        }

        public Task<InvoiceExtraction> ExtractAsync(IReadOnlyList<StoredInvoiceImage> images, CancellationToken cancellationToken)
        {
            return Task.FromResult(_invoiceExtraction);
        }
    }
}
