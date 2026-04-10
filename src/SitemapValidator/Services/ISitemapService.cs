namespace SitemapValidator.Services;

/// <summary>
/// Service for downloading and parsing XML sitemaps
/// </summary>
public interface ISitemapService
{
    /// <summary>
    /// Downloads and parses a sitemap from the specified URL
    /// </summary>
    /// <param name="sitemapUrl">The URL of the sitemap to download</param>
    /// <returns>A list of URLs found in the sitemap</returns>
    Task<List<string>> GetUrlsFromSitemap(string sitemapUrl);
}
