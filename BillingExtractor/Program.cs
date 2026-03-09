using BillingExtractor.Application.Invoices;
using BillingExtractor.Application.Invoices.Contracts;
using BillingExtractor.Infrastructure.Extraction;
using BillingExtractor.Infrastructure.Persistence;
using BillingExtractor.Infrastructure.Storage;
using BillingExtractor.Options;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection(LlmOptions.SectionName));
builder.Services.AddSingleton<IInvoiceRepository, FileJsonInvoiceRepository>();
builder.Services.AddSingleton<LocalInvoiceImageStorage>();
builder.Services.AddScoped<InvoiceProcessingService>();
builder.Services.AddScoped<InvoiceQueryService>();
builder.Services.AddHttpClient<IInvoiceExtractionGateway, OpenAiInvoiceExtractionGateway>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/openapi/billing-extractor.yaml", async (IWebHostEnvironment env) =>
{
    var path = Path.Combine(env.WebRootPath, "openapi.yaml");
    var content = await File.ReadAllTextAsync(path);
    return Results.Content(content, "application/yaml");
});

app.MapScalarApiReference(options =>
{
    options.WithTitle("Billing Extractor API")
           .WithOpenApiRoutePattern("/openapi/billing-extractor.yaml");
});

app.MapGet("/api/invoices", async (InvoiceQueryService queryService, CancellationToken cancellationToken) =>
{
    var invoices = await queryService.GetInvoicesAsync(cancellationToken);
    return Results.Ok(invoices);
});

app.MapPost("/api/invoices/extract", async (
    HttpRequest request,
    LocalInvoiceImageStorage imageStorage,
    InvoiceProcessingService processingService,
    CancellationToken cancellationToken) =>
{
    if (!request.HasFormContentType)
    {
        return Results.BadRequest(new { error = "Request must be multipart/form-data." });
    }

    var form = await request.ReadFormAsync(cancellationToken);
    try
    {
        var storedImages = await imageStorage.SaveAsync(form.Files, cancellationToken);
        var processedInvoice = await processingService.ProcessAsync(storedImages, cancellationToken);
        return Results.Ok(processedInvoice);
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (Exception ex)
    {
        return Results.Problem($"Invoice extraction failed: {ex.Message}");
    }
})
.DisableAntiforgery();

app.Run();
