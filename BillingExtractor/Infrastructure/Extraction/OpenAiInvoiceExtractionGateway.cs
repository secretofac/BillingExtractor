using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BillingExtractor.Application.Invoices.Contracts;
using BillingExtractor.Domain.Invoices;
using BillingExtractor.Options;
using Microsoft.Extensions.Options;

namespace BillingExtractor.Infrastructure.Extraction;

public sealed class OpenAiInvoiceExtractionGateway : IInvoiceExtractionGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;
    private readonly LlmOptions _options;

    public OpenAiInvoiceExtractionGateway(HttpClient httpClient, IOptions<LlmOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<InvoiceExtraction> ExtractAsync(
        IReadOnlyList<StoredInvoiceImage> images,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new InvalidOperationException(
                "LLM API key is missing. Set Llm:ApiKey in configuration or the Llm__ApiKey environment variable.");
        }

        if (images.Count == 0)
        {
            throw new InvalidOperationException("At least one invoice image is required.");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_options.BaseUrl.TrimEnd('/')}/chat/completions");

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        var userContent = new List<object>
        {
            new
            {
                type = "text",
                text =
                    """
                    You are looking at a supplier invoice. It may span multiple images in page order — treat them as one document.

                    Extract the following fields and return ONLY a JSON object. No markdown, no explanation, no extra keys.

                    Required JSON structure:
                    {
                      "invoiceNumber": "<exact invoice/receipt number printed on the document, or empty string if absent>",
                      "invoiceDate": "<date in YYYY-MM-DD format, or empty string if absent>",
                      "vendorName": "<full legal name of the supplier/vendor, or empty string if absent>",
                      "totalAmount": <the final NET TOTAL DUE or GRAND TOTAL from the payment summary section as a decimal; use 0 if absent>,
                      "lineItems": [
                        {
                          "description": "<product or service description>",
                          "quantity": <numeric quantity as decimal, use 1 if not stated>,
                          "unitPrice": <price per unit as decimal, use 0 if not stated>,
                          "lineTotal": <quantity × unitPrice as decimal>
                        }
                      ]
                    }

                    CRITICAL rules for lineItems:
                    - Include ONLY product or service line items (goods ordered, services rendered).
                    - DO NOT include any payment summary rows in lineItems. Payment summary rows are: subtotals, page subtotals, gross total, discounts, adjustments, delivery fees, taxes, net total, amount due, or any row that summarises other rows.
                    - The payment summary section (if present) exists solely to provide the totalAmount value above.
                    - All monetary values must be plain decimal numbers (e.g. 12.50), never strings.
                    - Dates must be YYYY-MM-DD. If only month and year are visible, use the first day of that month.
                    - Collect line items from every page of the document.
                    - If a field cannot be determined from the document, use an empty string for text fields and 0 for numeric fields.
                    - Do not invent or guess values that are not visible in the images.
                    """
            }
        };

        foreach (var image in images)
        {
            var mediaType = string.IsNullOrWhiteSpace(image.ContentType)
                ? GetMediaTypeFromPath(image.StoredFilePath)
                : image.ContentType;

            var imageBytes = await File.ReadAllBytesAsync(image.StoredFilePath, cancellationToken);
            var dataUrl = $"data:{mediaType};base64,{Convert.ToBase64String(imageBytes)}";

            userContent.Add(new
            {
                type = "image_url",
                image_url = new
                {
                    url = dataUrl,
                    detail = "high"
                }
            });
        }

        var requestBody = new
        {
            model = _options.Model,
            temperature = 0,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new
                {
                    role = "system",
                    content =
                        "You are a precise invoice data extraction engine. " +
                        "Your only job is to read supplier invoice images and return a single valid JSON object. " +
                        "Never include markdown fences, commentary, or any text outside the JSON object. " +
                        "Follow the user's field definitions and rules exactly."
                },
                new
                {
                    role = "user",
                    content = userContent
                }
            }
        };

        request.Content = new StringContent(
            JsonSerializer.Serialize(requestBody, JsonOptions),
            Encoding.UTF8,
            "application/json");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"The LLM provider returned {(int)response.StatusCode}: {responseText}");
        }

        using var responseDocument = JsonDocument.Parse(responseText);
        var content = responseDocument.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("The LLM provider returned an empty response.");
        }

        var cleanedJson = UnwrapJson(content);
        var payload = JsonSerializer.Deserialize<ExtractionPayload>(cleanedJson, JsonOptions);
        if (payload is null)
        {
            throw new InvalidOperationException("The LLM response could not be parsed into an invoice payload.");
        }

        return new InvoiceExtraction
        {
            InvoiceNumber = payload.InvoiceNumber,
            InvoiceDate = payload.InvoiceDate,
            VendorName = payload.VendorName,
            TotalAmount = payload.TotalAmount,
            LineItems = payload.LineItems.Select(x => new InvoiceLineItem
            {
                Description = x.Description,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                LineTotal = x.LineTotal
            }).ToList(),
            RawJson = cleanedJson
        };
    }

    private static string UnwrapJson(string content)
    {
        var trimmed = content.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var lines = trimmed
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(x => !x.StartsWith("```", StringComparison.Ordinal))
            .ToArray();

        return string.Join('\n', lines);
    }

    private static string GetMediaTypeFromPath(string imagePath)
    {
        return Path.GetExtension(imagePath).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" => "image/jpeg",
            ".jpeg" => "image/jpeg",
            _ => "application/octet-stream"
        };
    }

    private sealed class ExtractionPayload
    {
        public string InvoiceNumber { get; init; } = string.Empty;

        public string InvoiceDate { get; init; } = string.Empty;

        public string VendorName { get; init; } = string.Empty;

        public decimal TotalAmount { get; init; }

        public List<ExtractionLineItemPayload> LineItems { get; init; } = [];
    }

    private sealed class ExtractionLineItemPayload
    {
        public string Description { get; init; } = string.Empty;

        public decimal Quantity { get; init; }

        public decimal UnitPrice { get; init; }

        public decimal LineTotal { get; init; }
    }
}
