# Sitemap Validator

A .NET console application that validates URLs from an XML sitemap by replacing the domain and checking HTTP status codes.

## Features

- Downloads and parses XML sitemaps
- Replaces domain in URLs with a specified alternate domain
- Validates URLs return either:
  - HTTP 200 (OK) status, or
  - HTTP 301 (Moved Permanently) that redirects to a page returning 200
- Concurrent URL validation with configurable concurrency
- Comprehensive logging and progress tracking

## Requirements

- .NET 8.0 SDK or later

## Building

```powershell
dotnet build
```

## Usage

### Basic Usage

```powershell
dotnet run --project SitemapValidator -- --sitemap-url "https://example.com/sitemap.xml" --replace-domain "newdomain.com"
```

### Options

- `-s, --sitemap-url` (required): The URL of the XML sitemap to validate
- `-d, --replace-domain` (required): The domain to replace in URLs (e.g., newdomain.com or https://newdomain.com)
- `-c, --max-concurrency` (optional): Maximum number of concurrent requests (default: 10)
- `-t, --timeout` (optional): HTTP request timeout in seconds (default: 30)

### Examples

**Basic validation:**
```powershell
dotnet run --project SitemapValidator -- -s "https://oldsite.com/sitemap.xml" -d "newsite.com"
```

**With custom concurrency and timeout:**
```powershell
dotnet run --project SitemapValidator -- -s "https://oldsite.com/sitemap.xml" -d "newsite.com" -c 20 -t 60
```

**Using the built executable:**
```powershell
# After building
cd SitemapValidator\bin\Debug\net8.0
.\SitemapValidator.exe -s "https://oldsite.com/sitemap.xml" -d "newsite.com"
```

## Output

The application provides:
- Real-time progress updates during validation
- Summary of validation results
- Detailed list of any invalid URLs with status codes and error messages

Example output:
```
info: SitemapValidator.Services.SitemapService[0]
      Downloading sitemap from https://example.com/sitemap.xml
info: SitemapValidator.Services.SitemapService[0]
      Found 150 URLs in sitemap
info: SitemapValidator.Services.SitemapValidatorService[0]
      Validating 150 URLs with domain replacement
info: SitemapValidator.Services.SitemapValidatorService[0]
      Progress: 10/150 URLs validated
...
info: SitemapValidator.Services.SitemapValidatorService[0]
      === VALIDATION RESULTS ===
info: SitemapValidator.Services.SitemapValidatorService[0]
      Total URLs: 150
info: SitemapValidator.Services.SitemapValidatorService[0]
      Valid URLs: 145
info: SitemapValidator.Services.SitemapValidatorService[0]
      Invalid URLs: 5
```

## Architecture

The application follows clean architecture principles with:

- **Program.cs**: Entry point with command-line parsing and dependency injection setup
- **Services**:
  - `ISitemapService`/`SitemapService`: Sitemap download and XML parsing
  - `IUrlValidatorService`/`UrlValidatorService`: URL validation with HTTP status checking
  - `ISitemapValidatorService`/`SitemapValidatorService`: Orchestrates the validation process
  - `ValidationResult`: Data model for validation results

## Security Features

- TLS 1.2+ enforced for all HTTPS connections
- Proper exception handling with detailed logging
- Input validation for all parameters
- Configurable timeouts to prevent hanging requests

## Notes

- The application only processes individual sitemaps, not sitemap index files
- Self-signed certificates are accepted (for testing purposes)
- Failed URLs are logged with detailed error information for troubleshooting
