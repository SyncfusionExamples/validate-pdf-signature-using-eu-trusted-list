using Microsoft.Extensions.Options;
using Syncfusion.Pdf.Security;

namespace ValidatePdfSignatureUsingEUTrustedList.WebApi.Services;

/// <summary>
/// Owns the single, shared <see cref="PdfTrustedListProvider"/> of the application.
/// The provider is thread safe, so one instance serves all requests.
/// </summary>
public sealed class TrustedListService
{
    private readonly ILogger<TrustedListService> _logger;

    public TrustedListService(IOptions<TrustedListOptions> options, IHostEnvironment environment, ILogger<TrustedListService> logger)
    {
        _logger = logger;

        TrustedListOptions trustedListOptions = options.Value;
        string cacheDirectory = Path.IsPathRooted(trustedListOptions.CacheDirectory)
            ? trustedListOptions.CacheDirectory
            : Path.Combine(environment.ContentRootPath, trustedListOptions.CacheDirectory);

        PdfTrustedListSettings settings = new PdfTrustedListSettings();
        // Cache the LOTL and member-state lists locally; only missing or stale files are downloaded again.
        settings.CacheDirectory = cacheDirectory;
        // Skip a member-state list that fails to load instead of stopping the whole load.
        settings.CountryFailureAction = PdfTrustedListCountryFailureAction.Skip;
        // Do not let one unreachable member-state server delay the whole load.
        if (trustedListOptions.RequestTimeoutSeconds > 0)
            settings.RequestTimeout = TimeSpan.FromSeconds(trustedListOptions.RequestTimeoutSeconds);
        // Optional: limit the countries to load. Empty loads all EU/EEA countries.
        foreach (string country in trustedListOptions.IncludedCountries)
            settings.IncludedCountries.Add(country);
        // AutoRefresh (default: true) reloads the lists automatically when they are older than 24 hours.

        Provider = new PdfTrustedListProvider(settings);
    }

    /// <summary>
    /// Gets the shared trusted list provider.
    /// </summary>
    public PdfTrustedListProvider Provider { get; }

    /// <summary>
    /// Gets a value indicating whether the trusted lists were loaded and can be used.
    /// </summary>
    public bool IsAvailable
    {
        get
        {
            PdfTrustedListStatus status = Provider.LoadResult.Status;
            return status != PdfTrustedListStatus.Invalid && status != PdfTrustedListStatus.NotLoaded;
        }
    }

    /// <summary>
    /// Downloads (or reads from the cache) the LOTL and the member-state trusted lists.
    /// </summary>
    public void Load()
    {
        _logger.LogInformation("Loading the EU List of Trusted Lists (LOTL). This can take a minute on the first start...");
        Provider.Load();

        PdfTrustedListLoadResult result = Provider.LoadResult;
        _logger.LogInformation("EU trusted lists loaded: {Status}, {Valid} of {Total} member-state lists available.",
            result.Status,
            result.Countries.Count(c => c.Status == PdfTrustedListCountryStatus.Valid),
            result.Countries.Count);
    }
}
