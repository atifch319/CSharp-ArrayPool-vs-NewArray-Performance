using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Services;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services
    .AddOptions<DocumentProcessingOptions>()
    .Bind(builder.Configuration.GetSection(DocumentProcessingOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<DocumentProcessingOptions>, DocumentProcessingOptionsValidator>();
builder.Services.AddSingleton<NewArrayDocumentProcessor>();
builder.Services.AddSingleton<ArrayPoolDocumentProcessor>();

int configuredMax = builder.Configuration.GetValue(
    $"{DocumentProcessingOptions.SectionName}:MaxPayloadBytes",
    DocumentProcessingOptions.DefaultMaxPayloadBytes);
if (configuredMax > 0 && configuredMax <= DocumentProcessingOptions.AbsoluteMaxPayloadBytes)
{
    builder.WebHost.ConfigureKestrel(server =>
    {
        // Base64 text is larger than the decoded bytes. Leave room for the JSON wrapper.
        server.Limits.MaxRequestBodySize = (long)configuredMax * 2 + 8_192;
    });
}

var app = builder.Build();
app.MapControllers();
app.Run();

public partial class Program;
