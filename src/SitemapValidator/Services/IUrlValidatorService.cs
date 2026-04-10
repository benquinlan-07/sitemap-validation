namespace SitemapValidator.Services;

/// <summary>
/// Service for validating URLs with HTTP requests
/// </summary>
public interface IUrlValidatorService
{
    /// <summary>
    /// Validates a URL by checking if it returns a 200 status or a 301 redirect to a 200 status
    /// </summary>
    /// <param name="originalUrl">The original URL from the sitemap</param>
    /// <param name="url">The URL to validate (with replaced domain)</param>
    /// <returns>A validation result containing status information</returns>
    Task<ValidationResult> ValidateUrl(string originalUrl, string url);
}
