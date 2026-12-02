namespace ValidatePdfSignatureUsingEUTrustedList.WebApi.Services;

/// <summary>
/// Settings of the EU trusted lists, bound from the "TrustedLists" section of appsettings.json.
/// </summary>
public sealed class TrustedListOptions
{
    public const string SectionName = "TrustedLists";

    /// <summary>
    /// Folder used to cache the LOTL and member-state trusted lists.
    /// A relative path is resolved against the application content root.
    /// </summary>
    public string CacheDirectory { get; set; } = "TrustedListCache";

    /// <summary>
    /// Country codes to load (for example "DE", "PT"). Empty loads all EU/EEA countries.
    /// </summary>
    public List<string> IncludedCountries { get; set; } = new();

    /// <summary>
    /// Timeout of each trusted list download, in seconds. A country whose server does not
    /// respond in time is skipped, so a short timeout keeps the startup load fast.
    /// </summary>
    public int RequestTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Whether the revocation status (OCSP/CRL) of the signer certificate is checked during validation.
    /// The check contacts the certificate authority's servers and can be slow when they are unreachable.
    /// </summary>
    public bool ValidateRevocationStatus { get; set; } = true;

    /// <summary>
    /// Maximum size of an uploaded PDF document, in megabytes.
    /// </summary>
    public int MaxUploadSizeMB { get; set; } = 25;
}
