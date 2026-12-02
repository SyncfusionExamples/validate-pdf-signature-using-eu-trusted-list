using Syncfusion.Pdf.Parsing;
using Syncfusion.Pdf.Security;
using ValidatePdfSignatureUsingEUTrustedList.WebApi.Models;

namespace ValidatePdfSignatureUsingEUTrustedList.WebApi.Services;

/// <summary>
/// Validates the digital signatures of a PDF document against the EU trusted lists.
/// </summary>
public sealed class PdfSignatureValidationService
{
    private readonly TrustedListService _trustedLists;
    private readonly TrustedListOptions _options;

    public PdfSignatureValidationService(TrustedListService trustedLists, Microsoft.Extensions.Options.IOptions<TrustedListOptions> options)
    {
        _trustedLists = trustedLists;
        _options = options.Value;
    }

    public SignatureValidationResponse Validate(Stream pdfStream, string fileName)
    {
        using PdfLoadedDocument loadedDocument = new PdfLoadedDocument(pdfStream);

        // Use the EU trusted lists as the trust source during signature validation.
        PdfSignatureValidationOptions options = new PdfSignatureValidationOptions();
        options.TrustedListProvider = _trustedLists.Provider;
        // Check the revocation status (OCSP/CRL) of the signer certificate.
        options.ValidateRevocationStatus = _options.ValidateRevocationStatus;

        List<SignatureInfo> signatures = new();
        if (loadedDocument.Form != null)
        {
            foreach (PdfLoadedField field in loadedDocument.Form.Fields)
            {
                if (field is not PdfLoadedSignatureField signatureField || !signatureField.IsSigned)
                    continue;

                PdfSignatureValidationResult result = signatureField.ValidateSignature(options);
                signatures.Add(new SignatureInfo(
                    Name: result.SignatureName,
                    Signer: signatureField.Signature?.Certificate?.SubjectName,
                    SignatureStatus: result.SignatureStatus.ToString(),
                    IsSignatureValid: result.IsSignatureValid,
                    IsDocumentModified: result.IsDocumentModified,
                    CryptographicStandard: result.CryptographicStandard.ToString(),
                    DigestAlgorithm: result.DigestAlgorithm.ToString(),
                    ValidationErrors: result.SignatureValidationErrors.Select(e => e.Message).ToList(),
                    TrustedList: ToTrustedListInfo(result.TrustedListResult)));
            }
        }

        return new SignatureValidationResponse(
            FileName: fileName,
            TrustedListStatus: _trustedLists.Provider.LoadResult.Status.ToString(),
            SignatureCount: signatures.Count,
            Signatures: signatures);
    }

    private static TrustedListInfo? ToTrustedListInfo(PdfTrustedListValidationResult? trust)
    {
        if (trust == null)
            return null;

        return new TrustedListInfo(
            IsTrusted: trust.IsTrusted,
            IsQualified: trust.IsQualified,
            ServiceProvider: trust.TrustedService?.ServiceProviderName,
            Service: trust.TrustedService?.ServiceName,
            Country: trust.TrustedService?.CountryCode,
            ServiceType: trust.TrustedService?.ServiceType.ToString(),
            ServiceStatus: trust.TrustedService?.ServiceStatus.ToString(),
            CertificatePath: trust.CertificatePath?
                .Select(e => new CertificatePathElement(e.Certificate.Subject, e.Source.ToString(), e.IsTrustAnchor))
                .ToList() ?? new List<CertificatePathElement>(),
            Errors: trust.Errors.Select(e => e.Message).ToList(),
            Warnings: trust.Warnings.ToList());
    }
}
