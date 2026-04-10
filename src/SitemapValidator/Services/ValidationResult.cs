namespace SitemapValidator.Services;

/// <summary>
/// Represents the result of a URL validation
/// </summary>
public class ValidationResult
{
    /// <summary>
    /// The original URL from the sitemap
    /// </summary>
    public string OriginalUrl { get; set; } = string.Empty;

    /// <summary>
    /// The URL that was validated (with replaced domain)
    /// </summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Whether the URL is valid (returns 200 or 301->200)
    /// </summary>
    public bool IsValid { get; set; }

    /// <summary>
    /// The HTTP status code returned
    /// </summary>
    public int? StatusCode { get; set; }

    /// <summary>
    /// The redirect URL if a 301 redirect was followed
    /// </summary>
    public string? RedirectUrl { get; set; }

    /// <summary>
    /// The HTTP status code of the redirect target
    /// </summary>
    public int? RedirectStatusCode { get; set; }

    /// <summary>
    /// Success message if validation passed
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// Error message if validation failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The time in milliseconds for the final page load after all redirects were followed
    /// </summary>
    public double? FinalRequestTimeMs { get; set; }
}
