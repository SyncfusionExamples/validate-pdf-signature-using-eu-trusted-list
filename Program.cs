using Microsoft.Extensions.Options;
using ValidatePdfSignatureUsingEUTrustedList.WebApi.Models;
using ValidatePdfSignatureUsingEUTrustedList.WebApi.Services;

var builder = WebApplication.CreateBuilder(args);

// Register the Syncfusion license key (set "Syncfusion:LicenseKey" in appsettings.json,
// user secrets or the Syncfusion__LicenseKey environment variable).
string? licenseKey = builder.Configuration["Syncfusion:LicenseKey"];
if (!string.IsNullOrWhiteSpace(licenseKey))
    Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(licenseKey);

// EU trusted list services.
builder.Services.Configure<TrustedListOptions>(builder.Configuration.GetSection(TrustedListOptions.SectionName));
builder.Services.AddSingleton<TrustedListService>();
builder.Services.AddSingleton<PdfSignatureValidationService>();

// OpenAPI document (/openapi/v1.json), shown with Swagger UI (/swagger).
builder.Services.AddOpenApi();

var app = builder.Build();

// Fetch the EU trusted lists in the background, so the application can accept requests immediately.
// Until they are loaded, the validation API returns HTTP 503 with the code "TrustedListsLoading".
// Later starts read the lists from the local cache.
app.Services.GetRequiredService<TrustedListService>().StartLoading(app.Lifetime.ApplicationStopping);

// Web page for uploading and validating a signed PDF (wwwroot/index.html).
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapOpenApi();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "Validate PDF Signature API v1");
    options.DocumentTitle = "Validate PDF Signature API";
});

// Validates the signatures of an uploaded PDF document against the EU trusted lists.
app.MapPost("/api/signatures/validate", async (
        IFormFile file,
        TrustedListService trustedLists,
        PdfSignatureValidationService validator,
        IOptions<TrustedListOptions> options,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
    {
        if (file.Length == 0)
            return Results.BadRequest(new ErrorResponse("The uploaded file is empty."));

        long maxBytes = options.Value.MaxUploadSizeMB * 1024L * 1024L;
        if (file.Length > maxBytes)
            return Results.BadRequest(new ErrorResponse($"The uploaded file exceeds the maximum size of {options.Value.MaxUploadSizeMB} MB."));

        // The EU trusted lists are still being fetched: ask the client to try again shortly.
        if (!trustedLists.IsLoaded)
        {
            httpContext.Response.Headers.RetryAfter = "5";
            return Results.Json(new ErrorResponse("The EU trusted lists (LOTL) are being fetched. Please try again in a few seconds.", "TrustedListsLoading"),
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        // Copy the upload to memory: the PDF parser needs a seekable stream.
        using MemoryStream pdfStream = new MemoryStream();
        await file.CopyToAsync(pdfStream, cancellationToken);
        pdfStream.Position = 0;

        if (!IsPdf(pdfStream))
            return Results.BadRequest(new ErrorResponse("The uploaded file is not a PDF document."));

        try
        {
            SignatureValidationResponse response = validator.Validate(pdfStream, file.FileName);
            return Results.Ok(response);
        }
        catch (Exception ex)
        {
            app.Logger.LogError(ex, "Validating '{FileName}' failed.", file.FileName);
            return Results.BadRequest(new ErrorResponse($"The PDF document could not be validated: {ex.Message}"));
        }
    })
    .DisableAntiforgery()
    .Accepts<IFormFile>("multipart/form-data")
    .Produces<SignatureValidationResponse>()
    .Produces<ErrorResponse>(StatusCodes.Status400BadRequest)
    .Produces<ErrorResponse>(StatusCodes.Status503ServiceUnavailable)
    .WithName("ValidatePdfSignatures")
    .WithSummary("Validate the digital signatures of a PDF document")
    .WithDescription("Upload a signed PDF document (multipart/form-data, field name \"file\"). Each signature is validated and checked against the EU List of Trusted Lists (LOTL).");

app.Run();

// Checks the "%PDF-" file header.
static bool IsPdf(Stream stream)
{
    Span<byte> header = stackalloc byte[5];
    int read = stream.Read(header);
    stream.Position = 0;
    return read == 5 && header.SequenceEqual("%PDF-"u8);
}
