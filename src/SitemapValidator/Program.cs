using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.CommandLine;
using SitemapValidator.Services;

namespace SitemapValidator;

public class Program
{
    public static async Task<int> Main(string[] args)
    {
        // Configure TLS 1.2+ for secure HTTP connections
        System.Net.ServicePointManager.SecurityProtocol = 
            System.Net.SecurityProtocolType.Tls12 | System.Net.SecurityProtocolType.Tls13;

        var rootCommand = new RootCommand("Sitemap URL Validator - Validates URLs from a sitemap XML file");

        var sitemapUrlOption = new Option<string>(
            aliases: new[] { "--sitemap-url", "-s" },
            description: "The URL of the XML sitemap to validate")
        {
            IsRequired = false
        };

        var replaceDomainOption = new Option<string>(
            aliases: new[] { "--replace-domain", "-d" },
            description: "The domain to replace in URLs (e.g., newdomain.com)")
        {
            IsRequired = false
        };

        var maxConcurrencyOption = new Option<int>(
            aliases: new[] { "--max-concurrency", "-c" },
            description: "Maximum number of concurrent requests",
            getDefaultValue: () => 10);

        var timeoutOption = new Option<int>(
            aliases: new[] { "--timeout", "-t" },
            description: "HTTP request timeout in seconds",
            getDefaultValue: () => 30);

        var finalOnlyOption = new Option<bool>(
            aliases: new[] { "--final-only", "-f" },
            description: "Suppress all progress output and only display the final validation results",
            getDefaultValue: () => false);

        rootCommand.AddOption(sitemapUrlOption);
        rootCommand.AddOption(replaceDomainOption);
        rootCommand.AddOption(maxConcurrencyOption);
        rootCommand.AddOption(timeoutOption);
        rootCommand.AddOption(finalOnlyOption);

        rootCommand.SetHandler(async (sitemapUrl, replaceDomain, maxConcurrency, timeout, finalOnly) =>
        {
            // Prompt for missing parameters
            if (string.IsNullOrWhiteSpace(sitemapUrl))
            {
                Console.Write("Enter the sitemap URL: ");
                sitemapUrl = Console.ReadLine();
                
                if (string.IsNullOrWhiteSpace(sitemapUrl))
                {
                    Console.WriteLine("Error: Sitemap URL is required.");
                    Environment.ExitCode = 1;
                    return;
                }
            }

            if (string.IsNullOrWhiteSpace(replaceDomain))
            {
                Console.Write("Enter the domain to replace (e.g., newdomain.com): ");
                replaceDomain = Console.ReadLine();
                
                if (string.IsNullOrWhiteSpace(replaceDomain))
                {
                    Console.WriteLine("Error: Replace domain is required.");
                    Environment.ExitCode = 1;
                    return;
                }
            }

            var host = CreateHostBuilder(args, maxConcurrency, timeout, finalOnly).Build();
            var validator = host.Services.GetRequiredService<ISitemapValidatorService>();
            var logger = host.Services.GetRequiredService<ILogger<Program>>();

            try
            {
                logger.LogInformation("Starting sitemap validation");
                logger.LogInformation("Sitemap URL: {SitemapUrl}", sitemapUrl);
                logger.LogInformation("Replace Domain: {ReplaceDomain}", replaceDomain);

                await validator.ValidateSitemap(sitemapUrl, replaceDomain);

                logger.LogInformation("Validation completed successfully");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred during validation");
                Environment.ExitCode = 1;
            }
        }, sitemapUrlOption, replaceDomainOption, maxConcurrencyOption, timeoutOption, finalOnlyOption);

        return await rootCommand.InvokeAsync(args);
    }

    private static IHostBuilder CreateHostBuilder(string[] args, int maxConcurrency, int timeout, bool finalOnly = false) =>
        Host.CreateDefaultBuilder(args)
            .ConfigureServices((context, services) =>
            {
                services.AddHttpClient<ISitemapService, SitemapService>(client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(timeout);
                })
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
                {
                    SslProtocols = System.Security.Authentication.SslProtocols.Tls12 | 
                                  System.Security.Authentication.SslProtocols.Tls13,
                    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                });

                services.AddHttpClient<IUrlValidatorService, UrlValidatorService>(client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(timeout);
                })
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
                {
                    AllowAutoRedirect = false,
                    SslProtocols = System.Security.Authentication.SslProtocols.Tls12 | 
                                  System.Security.Authentication.SslProtocols.Tls13,
                    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                });

                services.AddSingleton<ISitemapValidatorService>(sp => 
                    new SitemapValidatorService(
                        sp.GetRequiredService<ISitemapService>(),
                        sp.GetRequiredService<IUrlValidatorService>(),
                        sp.GetRequiredService<ILogger<SitemapValidatorService>>(),
                        maxConcurrency,
                        finalOnly
                    ));
            })
            .ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddConsole();
                logging.SetMinimumLevel(finalOnly ? LogLevel.Warning : LogLevel.Information);
            });
}
