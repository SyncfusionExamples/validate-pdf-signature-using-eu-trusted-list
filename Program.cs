using Syncfusion.Pdf.Parsing;
using Syncfusion.Pdf.Security;

// -----------------------------------------------------------------------------
// Validate the digital signatures of a PDF document against the EU List of
// Trusted Lists (LOTL) using Syncfusion PDF Library.
//
// The production EU LOTL (https://ec.europa.eu/tools/lotl/eu-lotl.xml) is used.
// -----------------------------------------------------------------------------

string dataFolder = Path.Combine(AppContext.BaseDirectory, "Data");

// Signed PDF document to validate. //Replace your path to the signed PDF document here.
string signedDocumentPath = Path.Combine(dataFolder, "test-signed.pdf");

// Folder used to cache the downloaded LOTL and member-state trusted lists.
string trustedListCacheFolder = Path.Combine(AppContext.BaseDirectory, "TrustedListCache", "EU-LOTL");

// Step 1: Load the trusted lists.
PdfTrustedListProvider trustedLists = LoadTrustedLists(trustedListCacheFolder);

// Step 2: Validate the signed PDF document with the trusted lists.
ValidateSignedPdfDocument(signedDocumentPath, trustedLists);

PdfTrustedListProvider LoadTrustedLists(string cacheFolder)
{
    Console.WriteLine("=== Loading the List of Trusted Lists (LOTL) ===");

    PdfTrustedListSettings settings = new PdfTrustedListSettings();
    // Cache the LOTL and member-state lists locally; only missing or stale files are downloaded again.
    settings.CacheDirectory = cacheFolder;
    // Skip a member-state list that fails to load instead of stopping the whole load.
    settings.CountryFailureAction = PdfTrustedListCountryFailureAction.Skip;   

    // Create the provider once and reuse it (it is thread safe).
    PdfTrustedListProvider provider = new PdfTrustedListProvider(settings);
    provider.Load();

    PdfTrustedListLoadResult loadResult = provider.LoadResult;
    Console.WriteLine($"LOTL URL          : {settings.ListOfTrustedListsUrl}");
    Console.WriteLine($"LOTL load status  : {loadResult.Status}");
    Console.WriteLine($"LOTL source       : {loadResult.Source}");
    Console.WriteLine($"LOTL signer       : {loadResult.LotlSignerCertificate?.Subject}");
    Console.WriteLine($"LOTL sequence     : {loadResult.SequenceNumber}");
    Console.WriteLine($"LOTL issue date   : {loadResult.ListIssueDate}");
    Console.WriteLine($"Trusted lists     : {loadResult.Countries.Count(c => c.Status == PdfTrustedListCountryStatus.Valid)} of {loadResult.Countries.Count} loaded");
    foreach (PdfTrustedListCountryResult country in loadResult.Countries)
    {
        Console.WriteLine($"  {country.CountryCode}: {country.Status}, services: {country.ServiceCount}");
        foreach (var countryError in country.Errors)
            Console.WriteLine($"      {countryError}");
    }
    foreach (string error in loadResult.Errors)
        Console.WriteLine($"  {error}");
    // Warnings are informational (for example, services without a digital identity are skipped).
    Console.WriteLine($"Load warnings     : {loadResult.Warnings.Count}");
    Console.WriteLine();

    return provider;
}

static void ValidateSignedPdfDocument(string signedDocumentPath, PdfTrustedListProvider trustedLists)
{
    Console.WriteLine("=== Validating the signed PDF document ===");
    Console.WriteLine($"Document              : {signedDocumentPath}");

    // Successful loading does not mean a certificate is trusted - check the load status first.
    PdfTrustedListStatus status = trustedLists.LoadResult.Status;
    if (status == PdfTrustedListStatus.Invalid || status == PdfTrustedListStatus.NotLoaded)
    {
        Console.WriteLine("The trusted lists could not be loaded. Trust information is not available.");
        return;
    }

    using FileStream documentStream = new FileStream(signedDocumentPath, FileMode.Open, FileAccess.Read);
    using PdfLoadedDocument loadedDocument = new PdfLoadedDocument(documentStream);

    // Use the trusted lists as the trust source during signature validation.
    PdfSignatureValidationOptions options = new PdfSignatureValidationOptions();
    options.TrustedListProvider = trustedLists;

    int signatureCount = 0;
    foreach (PdfLoadedField field in loadedDocument.Form.Fields)
    {
        if (field is not PdfLoadedSignatureField signatureField || !signatureField.IsSigned)
            continue;

        signatureCount++;
        PdfSignatureValidationResult result = signatureField.ValidateSignature(options);

        Console.WriteLine();
        Console.WriteLine($"Signature name        : {result.SignatureName}");
        Console.WriteLine($"Signer                : {signatureField.Signature?.Certificate?.SubjectName}");
        Console.WriteLine($"Signature status      : {result.SignatureStatus}");
        Console.WriteLine($"Signature valid       : {result.IsSignatureValid}");
        Console.WriteLine($"Document modified     : {result.IsDocumentModified}");
        Console.WriteLine($"Cryptographic standard: {result.CryptographicStandard}");
        Console.WriteLine($"Digest algorithm      : {result.DigestAlgorithm}");
        foreach (PdfSignatureValidationException error in result.SignatureValidationErrors)
            Console.WriteLine($"  Validation error: {error.Message}");

        // Trust decision based on the trusted lists.
        PdfTrustedListValidationResult? trust = result.TrustedListResult;
        Console.WriteLine();
        Console.WriteLine("--- Trusted list result ---");
        if (trust == null)
        {
            Console.WriteLine("No trusted list result was produced.");
            continue;
        }

        Console.WriteLine($"Trusted by LOTL       : {trust.IsTrusted}");
        Console.WriteLine($"Qualified (eIDAS)     : {trust.IsQualified}");
        if (trust.TrustedService != null)
        {
            Console.WriteLine($"Trust service provider: {trust.TrustedService.ServiceProviderName}");
            Console.WriteLine($"Trust service         : {trust.TrustedService.ServiceName}");
            Console.WriteLine($"Country               : {trust.TrustedService.CountryCode}");
            Console.WriteLine($"Service type          : {trust.TrustedService.ServiceType}");
            Console.WriteLine($"Service status        : {trust.TrustedService.ServiceStatus}");
        }

        if (trust.CertificatePath != null)
        {
            Console.WriteLine("Certificate path:");
            foreach (PdfTrustedCertificatePathElement element in trust.CertificatePath)
                Console.WriteLine($"  {element.Certificate.Subject} [{element.Source}]{(element.IsTrustAnchor ? " (trust anchor)" : string.Empty)}");
        }

        foreach (PdfTrustedListException error in trust.Errors)
            Console.WriteLine($"  Error  : {error.Message}");
        foreach (string warning in trust.Warnings)
            Console.WriteLine($"  Warning: {warning}");
    }

    if (signatureCount == 0)
        Console.WriteLine("The document does not contain any signed signature field.");
}
