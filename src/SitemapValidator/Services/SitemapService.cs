using Microsoft.Extensions.Logging;
using System.Xml.Linq;

namespace SitemapValidator.Services;

/// <summary>
/// Implementation of sitemap download and parsing service
/// </summary>
public class SitemapService : ISitemapService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<SitemapService> _logger;

    public SitemapService(HttpClient httpClient, ILogger<SitemapService> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<List<string>> GetUrlsFromSitemap(string sitemapUrl)
    {
        if (string.IsNullOrWhiteSpace(sitemapUrl))
        {
            throw new ArgumentException("Sitemap URL cannot be null or empty", nameof(sitemapUrl));
        }

        if (!Uri.TryCreate(sitemapUrl, UriKind.Absolute, out var uri))
        {
            throw new ArgumentException("Invalid sitemap URL format", nameof(sitemapUrl));
        }

        try
        {
            _logger.LogInformation("Downloading sitemap from {SitemapUrl}", sitemapUrl);

            var response = await _httpClient.GetAsync(sitemapUrl);
            response.EnsureSuccessStatusCode();

            var xmlContent = await response.Content.ReadAsStringAsync();
            
            _logger.LogInformation("Parsing sitemap XML");

            var urls = ParseSitemap(xmlContent);

            // If no URLs found, check if this is a sitemap index
            if (urls.Count == 0)
            {
                _logger.LogInformation("No URLs found in sitemap, checking if this is a sitemap index");
                urls = await ParseSitemapIndex(xmlContent);
            }

            _logger.LogInformation("Found {Count} URLs in total", urls.Count);

            return urls;
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException || !ex.CancellationToken.IsCancellationRequested)
        {
            _logger.LogError("Sitemap download timed out for {SitemapUrl}", sitemapUrl);
            throw new InvalidOperationException($"Sitemap download timed out for '{sitemapUrl}'. Consider increasing the --timeout value.", ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to download sitemap from {SitemapUrl}", sitemapUrl);
            throw new InvalidOperationException($"Failed to download sitemap: {ex.Message}", ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing sitemap from {SitemapUrl}", sitemapUrl);
            throw;
        }
    }

    private async Task<List<string>> ParseSitemapIndex(string xmlContent)
    {
        var allUrls = new List<string>();

        try
        {
            var doc = XDocument.Parse(xmlContent);
            var ns = doc.Root?.GetDefaultNamespace();

            if (ns == null)
            {
                throw new InvalidOperationException("Invalid sitemap XML: no namespace found");
            }

            var sitemapElements = doc.Descendants(ns + "sitemap");
            var sitemapUrls = new List<string>();

            foreach (var sitemapElement in sitemapElements)
            {
                var loc = sitemapElement.Element(ns + "loc")?.Value;
                if (!string.IsNullOrWhiteSpace(loc))
                {
                    sitemapUrls.Add(loc.Trim());
                }
            }

            if (sitemapUrls.Count == 0)
            {
                return allUrls;
            }

            _logger.LogInformation("Sitemap index detected with {Count} sitemaps", sitemapUrls.Count);

            foreach (var sitemapUrl in sitemapUrls)
            {
                try
                {
                    _logger.LogInformation("Processing sitemap: {SitemapUrl}", sitemapUrl);
                    var urls = await GetUrlsFromSitemap(sitemapUrl);
                    allUrls.AddRange(urls);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to process sitemap: {SitemapUrl}", sitemapUrl);
                }
            }

            return allUrls;
        }
        catch (System.Xml.XmlException ex)
        {
            _logger.LogError(ex, "Failed to parse sitemap index XML");
            throw new InvalidOperationException("Invalid sitemap index XML format", ex);
        }
    }

    private List<string> ParseSitemap(string xmlContent)
    {
        var urls = new List<string>();

        try
        {
            var doc = XDocument.Parse(xmlContent);
            var ns = doc.Root?.GetDefaultNamespace();

            if (ns == null)
            {
                throw new InvalidOperationException("Invalid sitemap XML: no namespace found");
            }

            // Handle standard sitemap
            var urlElements = doc.Descendants(ns + "url");
            foreach (var urlElement in urlElements)
            {
                var loc = urlElement.Element(ns + "loc")?.Value;
                if (!string.IsNullOrWhiteSpace(loc))
                {
                    urls.Add(loc.Trim());
                }
            }

            return urls;
        }
        catch (System.Xml.XmlException ex)
        {
            _logger.LogError(ex, "Failed to parse sitemap XML");
            throw new InvalidOperationException("Invalid sitemap XML format", ex);
        }
    }
}
