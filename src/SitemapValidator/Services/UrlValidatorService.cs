using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Net;

namespace SitemapValidator.Services;

public class UrlValidatorService : IUrlValidatorService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<UrlValidatorService> _logger;
    private readonly SemaphoreSlim _semaphore;
    private const int MaxConcurrentRequests = 10;
    private const int MaxRedirects = 20;

    public UrlValidatorService(HttpClient httpClient, ILogger<UrlValidatorService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _semaphore = new SemaphoreSlim(MaxConcurrentRequests);
    }

    public async Task<ValidationResult> ValidateUrl(string originalUrl, string url)
    {
        await _semaphore.WaitAsync();
        try
        {
            _logger.LogDebug("Validating URL: {Url}", url);

            var redirectChain = new List<(string Url, int StatusCode)>();
            var (finalResponse, finalRequestTimeMs) = await FollowRedirects(url, redirectChain);

            if (finalResponse.StatusCode == HttpStatusCode.OK)
            {
                var result = new ValidationResult
                {
                    OriginalUrl = originalUrl,
                    Url = url,
                    IsValid = true,
                    StatusCode = redirectChain.Count > 0 ? redirectChain[0].StatusCode : (int)finalResponse.StatusCode,
                    FinalRequestTimeMs = finalRequestTimeMs,
                    Message = redirectChain.Count > 0
                        ? $"URL redirected {redirectChain.Count} time(s) and returned 200 OK"
                        : "URL returned 200 OK"
                };

                // Set redirect information if there were redirects
                if (redirectChain.Count > 0)
                {
                    result.RedirectUrl = redirectChain.Last().Url;
                    result.RedirectStatusCode = (int)finalResponse.StatusCode;
                }

                return result;
            }

            return new ValidationResult
            {
                OriginalUrl = originalUrl,
                Url = url,
                IsValid = false,
                StatusCode = redirectChain.Count > 0 ? redirectChain[0].StatusCode : (int)finalResponse.StatusCode,
                RedirectUrl = redirectChain.Count > 0 ? redirectChain.Last().Url : null,
                RedirectStatusCode = redirectChain.Count > 0 ? (int)finalResponse.StatusCode : null,
                FinalRequestTimeMs = finalRequestTimeMs,
                Message = redirectChain.Count > 0
                    ? $"URL redirected {redirectChain.Count} time(s) but final response was {finalResponse.StatusCode}"
                    : $"URL returned {finalResponse.StatusCode}"
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Error validating URL: {Url}", url);
            return new ValidationResult
            {
                OriginalUrl = originalUrl,
                Url = url,
                IsValid = false,
                ErrorMessage = ex.Message
            };
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException || !ex.CancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Request timed out validating URL: {Url}", url);
            return new ValidationResult
            {
                OriginalUrl = originalUrl,
                Url = url,
                IsValid = false,
                ErrorMessage = "Request timed out"
            };
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Request was cancelled for URL: {Url}", url);
            return new ValidationResult
            {
                OriginalUrl = originalUrl,
                Url = url,
                IsValid = false,
                ErrorMessage = "Request was cancelled"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error validating URL: {Url}", url);
            return new ValidationResult
            {
                OriginalUrl = originalUrl,
                Url = url,
                IsValid = false,
                ErrorMessage = ex.Message
            };
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task<(HttpResponseMessage Response, double ElapsedMs)> FollowRedirects(string url, List<(string Url, int StatusCode)> redirectChain)
    {
        var currentUrl = url;
        var redirectCount = 0;

        while (redirectCount < MaxRedirects)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, currentUrl);
            var stopwatch = Stopwatch.StartNew();
            var response = await _httpClient.SendAsync(request);
            stopwatch.Stop();

            // If it's not a redirect, return the response with its elapsed time
            if (!IsRedirectStatusCode(response.StatusCode))
            {
                return (response, stopwatch.Elapsed.TotalMilliseconds);
            }

            // Get redirect location
            var redirectUrl = response.Headers.Location?.ToString();
            if (string.IsNullOrEmpty(redirectUrl))
            {
                _logger.LogWarning("Redirect detected but no Location header found for URL: {Url}", currentUrl);
                return (response, stopwatch.Elapsed.TotalMilliseconds);
            }

            // Make redirect URL absolute if it's relative
            if (!redirectUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                var baseUri = new Uri(currentUrl);
                redirectUrl = new Uri(baseUri, redirectUrl).AbsoluteUri;
            }

            // Add to redirect chain
            redirectChain.Add((redirectUrl, (int)response.StatusCode));
            
            _logger.LogDebug("Following redirect ({Count}/{Max}) from {From} to {To} [{StatusCode}]", 
                redirectCount + 1, MaxRedirects, currentUrl, redirectUrl, response.StatusCode);

            currentUrl = redirectUrl;
            redirectCount++;
        }

        // If we hit max redirects, throw exception
        throw new HttpRequestException($"Too many redirects (>{MaxRedirects}) detected for URL: {url}");
    }

    private bool IsRedirectStatusCode(HttpStatusCode statusCode)
    {
        return statusCode == HttpStatusCode.MovedPermanently ||
               statusCode == HttpStatusCode.Moved ||
               statusCode == HttpStatusCode.Redirect ||
               statusCode == HttpStatusCode.Found ||
               statusCode == HttpStatusCode.SeeOther ||
               statusCode == HttpStatusCode.TemporaryRedirect ||
               statusCode == HttpStatusCode.PermanentRedirect;
    }
}
