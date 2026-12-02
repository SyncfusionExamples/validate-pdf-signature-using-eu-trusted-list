namespace ValidatePdfSignatureUsingEUTrustedList.WebApi.Models;

/// <summary>Result of validating all signatures in a PDF document.</summary>
public sealed record SignatureValidationResponse(
    string FileName,
    string TrustedListStatus,
    int SignatureCount,
    IReadOnlyList<SignatureInfo> Signatures);

/// <summary>Validation result of one signature.</summary>
public sealed record SignatureInfo(
    string? Name,
    string? Signer,
    string SignatureStatus,
    bool IsSignatureValid,
    bool IsDocumentModified,
    string CryptographicStandard,
    string DigestAlgorithm,
    IReadOnlyList<string> ValidationErrors,
    TrustedListInfo? TrustedList);

/// <summary>Trust decision based on the EU trusted lists.</summary>
public sealed record TrustedListInfo(
    bool IsTrusted,
    bool IsQualified,
    string? ServiceProvider,
    string? Service,
    string? Country,
    string? ServiceType,
    string? ServiceStatus,
    IReadOnlyList<CertificatePathElement> CertificatePath,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

/// <summary>One certificate of the path from the signer to the trust anchor.</summary>
public sealed record CertificatePathElement(string Subject, string Source, bool IsTrustAnchor);

/// <summary>Error response. <paramref name="Code"/> is "TrustedListsLoading" while the EU trusted lists are being fetched.</summary>
public sealed record ErrorResponse(string Error, string? Code = null);
