using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace SitemapValidator.Services;

/// <summary>
/// Implementation of sitemap validation orchestration service
/// </summary>
public class SitemapValidatorService : ISitemapValidatorService
{
    private readonly ISitemapService _sitemapService;
    private readonly IUrlValidatorService _urlValidatorService;
    private readonly ILogger<SitemapValidatorService> _logger;
    private readonly int _maxConcurrency;
    private readonly bool _finalOnly;

    public SitemapValidatorService(
        ISitemapService sitemapService,
        IUrlValidatorService urlValidatorService,
        ILogger<SitemapValidatorService> logger,
        int maxConcurrency = 10,
        bool finalOnly = false)
    {
        _sitemapService = sitemapService ?? throw new ArgumentNullException(nameof(sitemapService));
        _urlValidatorService = urlValidatorService ?? throw new ArgumentNullException(nameof(urlValidatorService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _maxConcurrency = maxConcurrency > 0 ? maxConcurrency : 10;
        _finalOnly = finalOnly;
    }

    public async Task ValidateSitemap(string sitemapUrl, string replaceDomain)
    {
        if (string.IsNullOrWhiteSpace(sitemapUrl))
        {
            throw new ArgumentException("Sitemap URL cannot be null or empty", nameof(sitemapUrl));
        }

        if (string.IsNullOrWhiteSpace(replaceDomain))
        {
            throw new ArgumentException("Replace domain cannot be null or empty", nameof(replaceDomain));
        }

        // Normalize the replace domain
        replaceDomain = replaceDomain.Trim();
        
        // Parse the replacement domain to extract scheme, host, and port
        Uri? replacementUri = null;
        if (replaceDomain.StartsWith("http://") || replaceDomain.StartsWith("https://"))
        {
            if (!Uri.TryCreate(replaceDomain.TrimEnd('/'), UriKind.Absolute, out replacementUri))
            {
                throw new ArgumentException("Invalid replacement domain URL format", nameof(replaceDomain));
            }
        }
        else
        {
            // If no scheme provided, try to parse as host:port
            if (!Uri.TryCreate($"https://{replaceDomain}", UriKind.Absolute, out replacementUri))
            {
                throw new ArgumentException("Invalid replacement domain format", nameof(replaceDomain));
            }
        }

        _logger.LogInformation("Starting sitemap validation with max concurrency: {MaxConcurrency}", _maxConcurrency);

        // Get URLs from sitemap
        var urls = await _sitemapService.GetUrlsFromSitemap(sitemapUrl);

        if (urls.Count == 0)
        {
            _logger.LogWarning("No URLs found in sitemap");
            return;
        }

        // Replace domains and create URL pairs
        var urlPairs = urls.Select(originalUrl => new 
        { 
            Original = originalUrl, 
            Replaced = ReplaceDomain(originalUrl, replacementUri) 
        }).ToList();

        _logger.LogInformation("Validating {Count} URLs with domain replacement", urlPairs.Count);

        // Validate URLs with concurrency control
        var allResults = new ConcurrentBag<ValidationResult>();
        var completed = 0;
        var total = urlPairs.Count;

        var semaphore = new SemaphoreSlim(_maxConcurrency);
        var tasks = new List<Task>();

        foreach (var urlPair in urlPairs)
        {
            await semaphore.WaitAsync();

            var task = Task.Run(async () =>
            {
                try
                {
                    var result = await _urlValidatorService.ValidateUrl(urlPair.Original, urlPair.Replaced);
                    allResults.Add(result);

                    var current = Interlocked.Increment(ref completed);

                    if (_finalOnly)
                    {
                        var effectiveStatus = result.RedirectStatusCode ?? result.StatusCode;
                        var timeText = result.FinalRequestTimeMs.HasValue ? $"{result.FinalRequestTimeMs:F4}ms" : "unknown";
                        var statusText = effectiveStatus.HasValue ? $"{effectiveStatus} status" : "unknown status";
                        Console.WriteLine($"{current}/{total} Processed {result.Url} after {timeText} - {statusText}");
                    }
                    else if (current % 10 == 0 || current == total)
                    {
                        _logger.LogInformation("Progress: {Current}/{Total} URLs validated", current, total);
                    }
                }
                finally
                {
                    semaphore.Release();
                }
            });

            tasks.Add(task);
        }

        await Task.WhenAll(tasks);

        var validResults = allResults.Where(r => r.IsValid).ToList();
        var invalidResults = allResults.Where(r => !r.IsValid).ToList();

        // Export to CSV
        var csvFileName = $"sitemap-validation-{DateTime.Now:yyyyMMdd-HHmmss}.csv";
        ExportToCsv(allResults.OrderBy(r => r.OriginalUrl).ToList(), csvFileName);

        // Report results
        if (_finalOnly)
        {
            Console.WriteLine();
            Console.WriteLine("=== VALIDATION RESULTS ===");
            Console.WriteLine($"Total URLs: {total}");
            Console.WriteLine($"Valid URLs: {validResults.Count}");
            Console.WriteLine($"Invalid URLs: {invalidResults.Count}");
            Console.WriteLine();

            if (invalidResults.Any())
            {
                Console.WriteLine("=== INVALID URLS ===");
                foreach (var result in invalidResults.OrderBy(r => r.Url))
                {
                    var message = result.ErrorMessage ?? "Unknown error";
                    if (result.StatusCode.HasValue)
                        message = $"[{result.StatusCode}] {message}";
                    Console.WriteLine($"{result.Url} - {message}");
                }
                Console.WriteLine();
            }

            Console.WriteLine($"Results exported to: {csvFileName}");
            Console.WriteLine("Validation complete!");
        }
        else
        {
            _logger.LogInformation("");
            _logger.LogInformation("=== VALIDATION RESULTS ===");
            _logger.LogInformation("Total URLs: {Total}", total);
            _logger.LogInformation("Valid URLs: {Valid}", validResults.Count);
            _logger.LogInformation("Invalid URLs: {Invalid}", invalidResults.Count);
            _logger.LogInformation("");

            if (invalidResults.Any())
            {
                _logger.LogWarning("=== INVALID URLS ===");
                foreach (var result in invalidResults.OrderBy(r => r.Url))
                {
                    var message = result.ErrorMessage ?? "Unknown error";
                    if (result.StatusCode.HasValue)
                        message = $"[{result.StatusCode}] {message}";
                    _logger.LogWarning("{Url} - {Message}", result.Url, message);
                }
            }

            _logger.LogInformation("");
            _logger.LogInformation("Results exported to: {FileName}", csvFileName);
            _logger.LogInformation("Validation complete!");
        }
    }

    private string ReplaceDomain(string url, Uri replacementUri)
    {
        try
        {
            var uri = new Uri(url);
            var builder = new UriBuilder(uri)
            {
                Scheme = replacementUri.Scheme,
                Host = replacementUri.Host,
                Port = replacementUri.Port
            };
            return builder.Uri.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to replace domain for URL: {Url}", url);
            return url;
        }
    }

    private void ExportToCsv(List<ValidationResult> results, string fileName)
    {
        try
        {
            using var writer = new StreamWriter(fileName);
            
            // Write header
            writer.WriteLine("Original URL,Tested URL,Status Code,Redirect URL,Redirect Status Code,Is Valid,Final Request Time (ms),Message");

            // Write data
            foreach (var result in results)
            {
                var originalUrl = EscapeCsvField(result.OriginalUrl);
                var testedUrl = EscapeCsvField(result.Url);
                var statusCode = result.StatusCode?.ToString() ?? "";
                var redirectUrl = EscapeCsvField(result.RedirectUrl ?? "");
                var redirectStatusCode = result.RedirectStatusCode?.ToString() ?? "";
                var isValid = result.IsValid ? "Yes" : "No";
                var finalRequestTime = result.FinalRequestTimeMs?.ToString() ?? "";
                var message = EscapeCsvField(result.IsValid ? result.Message ?? "" : result.ErrorMessage ?? "");

                writer.WriteLine($"{originalUrl},{testedUrl},{statusCode},{redirectUrl},{redirectStatusCode},{isValid},{finalRequestTime},{message}");
            }

            _logger.LogInformation("CSV export completed successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to export results to CSV");
        }
    }

    private string EscapeCsvField(string field)
    {
        if (string.IsNullOrEmpty(field))
        {
            return "";
        }

        // Escape quotes and wrap in quotes if contains comma, quote, or newline
        if (field.Contains(',') || field.Contains('"') || field.Contains('\n') || field.Contains('\r'))
        {
            return $"\"{field.Replace("\"", "\"\"")}\"";
        }

        return field;
    }
}
