# Validate PDF Signature Using EU Trusted List – ASP.NET Core Web API

This sample is an ASP.NET Core **Web API** (.NET 10, Minimal APIs) that validates the digital signatures in a PDF document against the **EU List of Trusted Lists (LOTL)** using the [Syncfusion .NET PDF Library](https://www.syncfusion.com/document-sdk/net-pdf-library). It checks whether each signature is cryptographically valid and whether the signer's certificate chains to a trust service listed by an EU/EEA member state, including its **qualified (eIDAS)** status.

The sample includes:

- A REST API that accepts a signed PDF and returns the validation result as JSON.
- A web page to upload a PDF, validate it and view the result.
- Swagger UI to explore and try the API.

It uses only cross-platform APIs, so it runs on Windows and Linux.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Syncfusion.Pdf.Net.Core](https://www.nuget.org/packages/Syncfusion.Pdf.Net.Core) NuGet package, **version 35.2.13 or later** (the EU trusted list API, `PdfTrustedListProvider`, is not available in earlier versions)
- Internet access to download the trusted lists from `ec.europa.eu` and the member-state servers

## Run the sample

```powershell
cd ValidatePdfSignatureUsingEUTrustedList.WebApi
dotnet run
```

Then open:

| URL | Description |
|---|---|
| http://localhost:5243/ | Web page to upload and validate a signed PDF |
| http://localhost:5243/swagger | Swagger UI for the API |

When the application starts, it downloads the EU trusted lists before it starts accepting requests. The console shows `Loading the EU List of Trusted Lists (LOTL)...` and then `Now listening on: http://localhost:5243` once the lists are ready. The first start can take a minute; later starts read the lists from the local cache.

## Web page

1. Open http://localhost:5243/.
2. Click the upload area (or drag a file onto it) and choose a signed PDF document.
3. Click **Validate**.

For each signature, the page shows whether the signature is valid, whether the document was modified, whether the signer is trusted by the EU LOTL and qualified under eIDAS, the trust service details, the certificate path, and any errors or warnings.

Use the **API documentation (Swagger)** link at the top of the page to open Swagger UI.

## API

### `POST /api/signatures/validate`

Validates every signed signature field of an uploaded PDF document. Send the file as `multipart/form-data` with the field name `file`.

```powershell
curl.exe -F "file=@C:\path\to\signed.pdf" http://localhost:5243/api/signatures/validate
```

Response (shortened):

```json
{
  "fileName": "signed.pdf",
  "trustedListStatus": "PartiallyValid",
  "signatureCount": 1,
  "signatures": [
    {
      "name": "Signature1",
      "signer": "…",
      "signatureStatus": "Valid",
      "isSignatureValid": true,
      "isDocumentModified": false,
      "cryptographicStandard": "CMS",
      "digestAlgorithm": "SHA256",
      "validationErrors": [],
      "trustedList": {
        "isTrusted": true,
        "isQualified": true,
        "serviceProvider": "Agência para a Reforma Tecnológica do Estado, I. P.",
        "service": "Chave Móvel Digital 00003",
        "country": "PT",
        "serviceType": "QualifiedCertificateAuthority",
        "serviceStatus": "Granted",
        "certificatePath": [
          { "subject": "CN=…", "source": "Signature", "isTrustAnchor": false },
          { "subject": "CN=…", "source": "Signature", "isTrustAnchor": true }
        ],
        "errors": [],
        "warnings": []
      }
    }
  ]
}
```

| Status code | Meaning |
|---|---|
| `200` | The document was validated. A document without signatures returns `signatureCount: 0`. |
| `400` | The file is empty, too large, not a PDF, or could not be read. |
| `503` | The EU trusted lists could not be loaded (for example, no internet connection at startup). |

You can also send the request from Visual Studio or VS Code with [ValidatePdfSignatureUsingEUTrustedList.WebApi.http](ValidatePdfSignatureUsingEUTrustedList.WebApi.http).

## Configuration

Settings are in `appsettings.json`:

```json
"Syncfusion": {
  "LicenseKey": ""
},
"TrustedLists": {
  "CacheDirectory": "TrustedListCache",
  "IncludedCountries": [],
  "RequestTimeoutSeconds": 30,
  "ValidateRevocationStatus": true,
  "MaxUploadSizeMB": 25
}
```

| Setting | Description |
|---|---|
| `Syncfusion:LicenseKey` | Your Syncfusion license key. You can also set it with user secrets or the `Syncfusion__LicenseKey` environment variable. |
| `CacheDirectory` | Folder where the downloaded trusted lists are cached. A relative path is resolved against the application folder. On Linux, use a folder the application can write to. |
| `IncludedCountries` | Country codes to load, for example `["DE", "PT"]`. Empty loads all EU/EEA countries. |
| `RequestTimeoutSeconds` | Timeout of each trusted list download. A country whose server does not respond in time is skipped. |
| `ValidateRevocationStatus` | Checks whether the signer certificate is revoked (OCSP/CRL). This contacts the certificate authority's servers; when they are slow or unreachable, validation can take noticeably longer. |
| `MaxUploadSizeMB` | Maximum size of an uploaded PDF document. |

## How it works

### Load the EU trusted lists once

`TrustedListService` creates a single `PdfTrustedListProvider` that is shared by all requests (the provider is thread safe). `Program.cs` loads the lists once at startup, before the application accepts requests. The provider refreshes the lists automatically when they are older than 24 hours (`AutoRefresh`, enabled by default).

```csharp
PdfTrustedListSettings settings = new PdfTrustedListSettings();
settings.CacheDirectory = cacheDirectory;
settings.CountryFailureAction = PdfTrustedListCountryFailureAction.Skip;
settings.RequestTimeout = TimeSpan.FromSeconds(30);

PdfTrustedListProvider provider = new PdfTrustedListProvider(settings);
provider.Load();
```

```csharp
// Program.cs: load the trusted lists before the application starts accepting requests.
app.Services.GetRequiredService<TrustedListService>().Load();
```

> **Note:** A successful load does not mean a certificate is trusted. The API checks `LoadResult.Status` before validating.

### Validate the signatures

`PdfSignatureValidationService` passes the shared provider to `PdfSignatureValidationOptions.TrustedListProvider` and validates each signed signature field. The trust decision is returned in `PdfSignatureValidationResult.TrustedListResult`.

```csharp
using PdfLoadedDocument loadedDocument = new PdfLoadedDocument(pdfStream);

PdfSignatureValidationOptions options = new PdfSignatureValidationOptions();
options.TrustedListProvider = trustedListProvider;
options.ValidateRevocationStatus = true;

foreach (PdfLoadedField field in loadedDocument.Form.Fields)
{
    if (field is not PdfLoadedSignatureField signatureField || !signatureField.IsSigned)
        continue;

    PdfSignatureValidationResult result = signatureField.ValidateSignature(options);
    PdfTrustedListValidationResult? trust = result.TrustedListResult;
    // trust.IsTrusted, trust.IsQualified, trust.TrustedService, trust.CertificatePath, ...
}
```

## Project structure

```
ValidatePdfSignatureUsingEUTrustedList.WebApi/
├── Models/
│   └── ValidationModels.cs                  # JSON response models
├── Services/
│   ├── TrustedListOptions.cs                # Settings from appsettings.json
│   ├── TrustedListService.cs                # Shared PdfTrustedListProvider; loads the EU trusted lists
│   └── PdfSignatureValidationService.cs     # Validates the signatures of a PDF document
├── wwwroot/                                 # Upload web page (index.html, css, js)
├── Program.cs                               # Startup load, API endpoint, static files, OpenAPI and Swagger UI
├── appsettings.json
└── ValidatePdfSignatureUsingEUTrustedList.WebApi.http
```

## Notes

- To get a trusted result, the document must be signed with a certificate issued by a trust service provider listed in an EU/EEA trusted list (for example, a qualified signature certificate from a national eID or a qualified trust service provider).
- Member-state lists can occasionally fail to load because their server is unreachable or their list is out of date. Such countries are skipped; signatures from the other countries are still validated.
- The API validates the uploaded document in memory and does not store it.

## Resources

- [Working with digital signatures – Validate certificates using the EU LOTL](https://help.syncfusion.com/document-processing/pdf/pdf-library/net/working-with-digitalsignature#validate-certificates-using-the-eu-list-of-trusted-lists-lotl)
- [EU List of Trusted Lists](https://ec.europa.eu/tools/lotl/eu-lotl.xml)
- [EU Trusted List Browser](https://eidas.ec.europa.eu/efda/trust-services/browse/eidas/tls)
