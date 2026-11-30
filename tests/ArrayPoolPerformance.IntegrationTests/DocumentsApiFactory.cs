using System.Globalization;
using ArrayPoolPerformance.Api.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ArrayPoolPerformance.IntegrationTests;

public sealed class DocumentsApiFactory : WebApplicationFactory<Program>
{
    public CollectingLoggerProvider LoggerProvider { get; } = new();

    public int MaxPayloadBytes { get; init; } = 256;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{DocumentProcessingOptions.SectionName}:MaxPayloadBytes"] = MaxPayloadBytes.ToString(CultureInfo.InvariantCulture),
                [$"{DocumentProcessingOptions.SectionName}:ClearWorkingBuffers"] = "false"
            });
        });
        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
            logging.AddProvider(LoggerProvider);
            logging.SetMinimumLevel(LogLevel.Information);
        });
    }
}
