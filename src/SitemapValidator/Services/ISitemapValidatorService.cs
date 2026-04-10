namespace SitemapValidator.Services;

/// <summary>
/// Main service for orchestrating sitemap validation
/// </summary>
public interface ISitemapValidatorService
{
    /// <summary>
    /// Validates all URLs from a sitemap, replacing the domain and checking HTTP status
    /// </summary>
    /// <param name="sitemapUrl">The URL of the sitemap to validate</param>
    /// <param name="replaceDomain">The domain to replace in URLs</param>
    Task ValidateSitemap(string sitemapUrl, string replaceDomain);
}
