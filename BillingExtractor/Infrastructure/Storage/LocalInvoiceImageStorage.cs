using BillingExtractor.Application.Invoices.Contracts;

namespace BillingExtractor.Infrastructure.Storage;

public sealed class LocalInvoiceImageStorage
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png",
        ".jpg",
        ".jpeg"
    };

    private readonly string _uploadsDirectory;

    public LocalInvoiceImageStorage(IWebHostEnvironment environment)
    {
        _uploadsDirectory = Path.Combine(environment.ContentRootPath, "App_Data", "uploads");
        Directory.CreateDirectory(_uploadsDirectory);
    }

    public async Task<IReadOnlyList<StoredInvoiceImage>> SaveAsync(
        IFormFileCollection files,
        CancellationToken cancellationToken)
    {
        if (files.Count == 0 || files.All(x => x.Length == 0))
        {
            throw new InvalidOperationException("Please upload at least one PNG or JPG invoice image.");
        }

        if (files.Any(x => !AllowedExtensions.Contains(Path.GetExtension(x.FileName))))
        {
            throw new InvalidOperationException("Only PNG and JPG images are supported.");
        }

        var storedImages = new List<StoredInvoiceImage>();
        foreach (var file in files.Where(x => x.Length > 0))
        {
            var extension = Path.GetExtension(file.FileName);
            var storedFileName = $"{Guid.NewGuid():N}{extension}";
            var storedFilePath = Path.Combine(_uploadsDirectory, storedFileName);

            await using var output = File.Create(storedFilePath);
            await file.CopyToAsync(output, cancellationToken);

            storedImages.Add(new StoredInvoiceImage
            {
                OriginalFileName = file.FileName,
                StoredFileName = storedFileName,
                StoredFilePath = storedFilePath,
                ContentType = file.ContentType
            });
        }

        return storedImages;
    }
}
