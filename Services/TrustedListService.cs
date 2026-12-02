using Microsoft.Extensions.Options;
using Syncfusion.Pdf.Security;

namespace ValidatePdfSignatureUsingEUTrustedList.WebApi.Services;

/// <summary>
/// Owns the single, shared <see cref="PdfTrustedListProvider"/> of the application.
/// The provider is thread safe, so one instance serves all requests.
/// </summary>
public sealed class TrustedListService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(1);

    private readonly ILogger<TrustedListService> _logger;
    private volatile bool _isLoaded;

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
    /// Gets a value indicating whether the trusted lists are loaded and can be used.
    /// While this is false, the lists are still being fetched.
    /// </summary>
    public bool IsLoaded => _isLoaded;

    /// <summary>
    /// Starts fetching (or reading from the cache) the LOTL and the member-state trusted lists
    /// in the background, so the application can accept requests immediately.
    /// If fetching fails, it is retried every minute.
    /// </summary>
    public void StartLoading(CancellationToken stoppingToken)
    {
        _ = Task.Run(async () =>
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (TryLoad())
                    return;

                try
                {
                    await Task.Delay(RetryDelay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }, stoppingToken);
    }

    private bool TryLoad()
    {
        try
        {
            _logger.LogInformation("Fetching the EU List of Trusted Lists (LOTL). This can take a minute on the first start...");
            Provider.Load();

            PdfTrustedListLoadResult result = Provider.LoadResult;
            if (result.Status == PdfTrustedListStatus.Invalid || result.Status == PdfTrustedListStatus.NotLoaded)
            {
                _logger.LogWarning("The EU trusted lists could not be loaded ({Status}). Retrying in {Delay}.", result.Status, RetryDelay);
                return false;
            }

            _isLoaded = true;
            _logger.LogInformation("EU trusted lists loaded: {Status}, {Valid} of {Total} member-state lists available.",
                result.Status,
                result.Countries.Count(c => c.Status == PdfTrustedListCountryStatus.Valid),
                result.Countries.Count);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Fetching the EU trusted lists failed. Retrying in {Delay}.", RetryDelay);
            return false;
        }
    }
}
