using Microsoft.Extensions.Options;

namespace ArrayPoolPerformance.Api.Configuration;

public sealed class DocumentProcessingOptionsValidator : IValidateOptions<DocumentProcessingOptions>
{
    public ValidateOptionsResult Validate(string? name, DocumentProcessingOptions options)
    {
        if (options is null)
        {
            return ValidateOptionsResult.Fail("Document processing options are required.");
        }

        if (options.MaxPayloadBytes <= 0 || options.MaxPayloadBytes > DocumentProcessingOptions.AbsoluteMaxPayloadBytes)
        {
            return ValidateOptionsResult.Fail(
                $"DocumentProcessing:MaxPayloadBytes must be between 1 and {DocumentProcessingOptions.AbsoluteMaxPayloadBytes}.");
        }

        return ValidateOptionsResult.Success;
    }

    public static void EnsureValid(DocumentProcessingOptions options)
    {
        ValidateOptionsResult result = new DocumentProcessingOptionsValidator().Validate(null, options);
        if (result.Failed)
        {
            throw new InvalidOperationException(result.FailureMessage);
        }
    }
}
