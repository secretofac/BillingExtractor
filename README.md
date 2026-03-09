# Billing Extractor

LLM-powered invoice ingestion system. Upload scanned supplier invoice images, extract structured billing data automatically, and flag common anomalies.

## Features

- **Automatic data extraction** — invoice number, date, vendor name, grand total, and all product line items extracted via a vision-capable LLM
- **Duplicate detection** — flags invoices whose number has already been processed with identical line items
- **Line-item append** — when the same invoice number arrives with new line items (e.g. additional pages), the items are merged into the existing record instead of rejected
- **Amount verification** — compares the sum of product line items against the payment summary grand total; warns on mismatch greater than $0.01

---

## Prerequisites

| Requirement | Version |
|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download) | 10.0 or later |
| A vision-capable LLM API key | Google Gemini (default) or any OpenAI-compatible provider |

---

## Project Structure

```
billingScanner/
├── BillingExtractor/               # ASP.NET Core web application
│   ├── Application/Invoices/       # Use-case services and DTOs
│   ├── Domain/Invoices/            # Core domain models
│   ├── Infrastructure/
│   │   ├── Extraction/             # LLM gateway (OpenAI-compatible)
│   │   ├── Persistence/            # File-based JSON invoice store
│   │   └── Storage/                # Local image upload storage
│   ├── Options/                    # LlmOptions configuration binding
│   ├── wwwroot/                    # React frontend (CDN, no build step)
│   ├── App_Data/                   # Runtime data (created automatically)
│   │   ├── processed-invoices.json # Persisted invoice records
│   │   └── uploads/                # Stored invoice images
│   ├── appsettings.json
│   └── Program.cs
├── BillingExtractor.Tests/         # xUnit unit tests
├── openapi.yaml                    # OpenAPI 3.1 specification
└── README.md
```

---

## Configuration

All LLM settings live under the `Llm` section.

### `appsettings.json` (defaults)

```json
{
  "Llm": {
    "ApiKey": "",
    "BaseUrl": "https://generativelanguage.googleapis.com/v1beta/openai",
    "Model": "gemini-3-flash-preview"
  }
}
```

| Key | Description | Default |
|---|---|---|
| `Llm:ApiKey` | API key for the LLM provider. **Required.** | _(empty)_ |
| `Llm:BaseUrl` | Base URL of an OpenAI-compatible chat completions endpoint. | Google Gemini v1beta |
| `Llm:Model` | Model identifier passed in every request. | `gemini-3-flash-preview` |

### Setting the API Key

**Option 1 — `appsettings.json` (development only, do not commit)**

```json
{
  "Llm": {
    "ApiKey": "your-api-key-here"
  }
}
```

**Option 2 — Environment variable (recommended for production)**

ASP.NET Core maps double-underscore `__` to the `:` separator:

```bash
# Linux / macOS
export Llm__ApiKey="your-api-key-here"

# Windows (Command Prompt)
set Llm__ApiKey=your-api-key-here

# Windows (PowerShell)
$env:Llm__ApiKey = "your-api-key-here"
```

**Option 3 — .NET User Secrets (development, keeps key out of source control)**

```bash
cd BillingExtractor
dotnet user-secrets set "Llm:ApiKey" "your-api-key-here"
```

### Using a Different LLM Provider

The gateway uses the OpenAI chat completions wire format, so any compatible provider works. Set `BaseUrl` and `Model` accordingly.

**OpenAI**
```json
{
  "Llm": {
    "ApiKey": "sk-...",
    "BaseUrl": "https://api.openai.com/v1",
    "Model": "gpt-4o"
  }
}
```

**Azure OpenAI**
```json
{
  "Llm": {
    "ApiKey": "your-azure-key",
    "BaseUrl": "https://<resource>.openai.azure.com/openai/deployments/<deployment>",
    "Model": "gpt-4o"
  }
}
```

> The model must support **vision (multimodal)** input. Text-only models will fail to process invoice images.

---

## Build

```bash
# Restore dependencies
dotnet restore

# Build the solution
dotnet build
```

---

## Run

```bash
cd BillingExtractor
dotnet run
```

The application starts on `http://localhost:5000` by default. Open that URL in a browser to access the UI.

To specify a different port:

```bash
dotnet run --urls "http://localhost:8080"
```

### First-time startup

The following directories are created automatically on first run:

- `BillingExtractor/App_Data/` — invoice persistence store
- `BillingExtractor/App_Data/uploads/` — uploaded invoice images

No database setup or migrations are required.

---

## Test

```bash
dotnet test
```

The test project (`BillingExtractor.Tests`) uses **xUnit** and contains unit tests for:

- Duplicate invoice detection
- Amount mismatch warning generation
- Invoice persistence after processing

All tests use in-memory fakes — no LLM API key or network access is required to run them.

---

## API Reference

The full OpenAPI 3.1 specification is in [`openapi.yaml`](./openapi.yaml).

### Endpoints

| Method | Path | Description |
|---|---|---|
| `GET` | `/api/invoices` | Return all processed invoices |
| `POST` | `/api/invoices/extract` | Extract a single invoice (one or more pages) |

### Quick examples

**Extract a single invoice**

```bash
curl -X POST http://localhost:5000/api/invoices/extract \
  -F "files=@invoice-page1.png" \
  -F "files=@invoice-page2.png"
```

**List all invoices**

```bash
curl http://localhost:5000/api/invoices
```

### Validation behaviour

| Scenario | Behaviour |
|---|---|
| Same invoice number, identical line items | Flagged as `Duplicate`. Warning added. `duplicateOfInvoiceId` set. |
| Same invoice number, new line items | New items **appended** to existing record. No duplicate flag. |
| Line-item sum ≠ grand total (> $0.01 difference) | `AmountMismatch` warning added. Invoice still persisted. |

---

## Data Storage

Invoices are persisted as a JSON array in `App_Data/processed-invoices.json`. This file is created automatically and is human-readable. Uploaded images are stored in `App_Data/uploads/` with UUID-based file names.

> This is a file-based store suitable for development and small workloads. For production use, replace `FileJsonInvoiceRepository` with a database-backed implementation of `IInvoiceRepository`.

---

## Supported Image Formats

| Format | MIME Type |
|---|---|
| PNG | `image/png` |
| JPEG | `image/jpeg` |
