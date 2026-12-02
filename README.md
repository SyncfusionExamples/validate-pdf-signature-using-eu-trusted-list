# Validate PDF Signature Using EU Trusted List

This sample shows how to validate the digital signatures in a PDF document against the **EU List of Trusted Lists (LOTL)** using the [Syncfusion .NET PDF Library](https://www.syncfusion.com/document-sdk/net-pdf-library). It checks whether each signature is cryptographically valid and whether the signer's certificate chains to a trust service listed by an EU/EEA member state, including its **qualified (eIDAS)** status.

## Features

- Loads and authenticates the official EU LOTL and the member-state trusted lists.
- Caches the trusted lists locally, so only missing or stale lists are downloaded on later runs.
- Skips a member-state list that cannot be loaded instead of failing the whole load.
- Validates every signed signature field in the PDF document.
- Reports the trust decision: trusted / qualified status, trust service provider, country, service type, service status and certificate path.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Syncfusion.Pdf.Net.Core](https://www.nuget.org/packages/Syncfusion.Pdf.Net.Core) NuGet package (version 35.2.15 or later)
- Internet access to download the trusted lists from `ec.europa.eu` and the member-state servers (only the first time, or when the cached lists are out of date)

## Project structure

```
ValidatePdfSignatureUsingEUTrustedList/
├── Data/                                        # Place your signed PDF document here
├── Program.cs                                   # Loads the trusted lists and validates the signatures
└── ValidatePdfSignatureUsingEUTrustedList.csproj
```

## Add your signed PDF document

The repository does not include a signed PDF document. Before running the sample:

1. Copy your signed PDF document into the `Data` folder.
2. Update the file name in `Program.cs` to match your document:

   ```csharp
   string signedDocumentPath = Path.Combine(dataFolder, "test-signed.pdf");
   ```

Files in the `Data` folder are copied to the output folder when the project is built, and they are excluded from Git by `.gitignore`.

> **Tip:** To get a trusted result, the document must be signed with a certificate issued by a trust service provider listed in an EU/EEA trusted list (for example, a qualified signature certificate from a national eID or a qualified trust service provider).

## Run the sample

```powershell
cd ValidatePdfSignatureUsingEUTrustedList
dotnet run
```

## How it works

### 1. Load the EU trusted lists

`PdfTrustedListProvider` downloads the EU LOTL, verifies its signature against the certificates published in the Official Journal of the EU, and then loads the trusted list of each member state.

```csharp
PdfTrustedListSettings settings = new PdfTrustedListSettings();
// Cache the LOTL and member-state lists locally.
settings.CacheDirectory = cacheFolder;
// Skip a member-state list that fails to load instead of stopping the whole load.
settings.CountryFailureAction = PdfTrustedListCountryFailureAction.Skip;

// Create the provider once and reuse it (it is thread safe).
PdfTrustedListProvider provider = new PdfTrustedListProvider(settings);
provider.Load();

PdfTrustedListLoadResult loadResult = provider.LoadResult;
```

> **Note:** A successful load does not mean a certificate is trusted. Check `LoadResult.Status` before relying on the trust information.

### 2. Validate the signatures with the trusted lists

Pass the provider to `PdfSignatureValidationOptions.TrustedListProvider` and validate each signed signature field. The trust decision is returned in `PdfSignatureValidationResult.TrustedListResult`.

```csharp
using FileStream documentStream = new FileStream(signedDocumentPath, FileMode.Open, FileAccess.Read);
using PdfLoadedDocument loadedDocument = new PdfLoadedDocument(documentStream);

PdfSignatureValidationOptions options = new PdfSignatureValidationOptions();
options.TrustedListProvider = trustedLists;

foreach (PdfLoadedField field in loadedDocument.Form.Fields)
{
    if (field is not PdfLoadedSignatureField signatureField || !signatureField.IsSigned)
        continue;

    PdfSignatureValidationResult result = signatureField.ValidateSignature(options);

    PdfTrustedListValidationResult? trust = result.TrustedListResult;
    if (trust != null && trust.IsTrusted)
    {
        Console.WriteLine($"Trusted service provider: {trust.TrustedService.ServiceProviderName}");
        Console.WriteLine($"Qualified (eIDAS)       : {trust.IsQualified}");
    }
}
```

## Sample output

```
=== Loading the List of Trusted Lists (LOTL) ===
LOTL URL          : https://ec.europa.eu/tools/lotl/eu-lotl.xml
LOTL load status  : PartiallyValid
LOTL source       : Online
Trusted lists     : 29 of 31 loaded
  ...
  PT: Valid, services: 112
  ...
Load warnings     : 68

=== Validating the signed PDF document ===
Signature name        : Signature1
Signature status      : Valid
Signature valid       : True
Document modified     : False
Cryptographic standard: CMS
Digest algorithm      : SHA256

--- Trusted list result ---
Trusted by LOTL       : True
Qualified (eIDAS)     : True
Trust service         : Chave Móvel Digital 00003
Country               : PT
Service type          : QualifiedCertificateAuthority
Service status        : Granted
```

## Understanding the results

| Output | Meaning |
|---|---|
| `LOTL load status` | `Valid` – all lists loaded; `PartiallyValid` – some member-state lists could not be loaded (they are listed with their errors); `Invalid` / `NotLoaded` – no trust information is available. |
| `Load warnings` | Informational messages, for example services that are listed without a certificate and are therefore skipped. |
| `Signature valid` | The signature is cryptographically valid and the document has not been changed since signing. |
| `Trusted by LOTL` | The signer's certificate chains to a trust service listed in an EU/EEA trusted list. |
| `Qualified (eIDAS)` | The trust service is a qualified service under eIDAS. |
| `Certificate path` | The certificate chain from the signer to the trust anchor taken from the trusted list. |

> **Note:** Member-state lists can occasionally fail to load because their server is unreachable or their list is out of date. Such countries are skipped and reported in the output; signatures from the other countries are still validated.

## Resources

- [Working with digital signatures – Validate certificates using the EU LOTL](https://help.syncfusion.com/document-processing/pdf/pdf-library/net/working-with-digitalsignature#validate-certificates-using-the-eu-list-of-trusted-lists-lotl)
- [EU List of Trusted Lists](https://ec.europa.eu/tools/lotl/eu-lotl.xml)
- [EU Trusted List Browser](https://eidas.ec.europa.eu/efda/trust-services/browse/eidas/tls)
