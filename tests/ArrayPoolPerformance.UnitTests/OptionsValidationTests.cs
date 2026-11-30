using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Services;
using Microsoft.Extensions.Options;

namespace ArrayPoolPerformance.UnitTests;

public sealed class OptionsValidationTests
{
    [Fact]
    public void Defaults_AreValid()
    {
        var options = new DocumentProcessingOptions();

        ValidateOptionsResult result = new DocumentProcessingOptionsValidator().Validate(null, options);

        Assert.True(result.Succeeded);
        Assert.Equal(1_048_576, options.MaxPayloadBytes);
        Assert.False(options.ClearWorkingBuffers);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(DocumentProcessingOptions.AbsoluteMaxPayloadBytes + 1)]
    public void Validator_RejectsLimitOutsideTheAllowedRange(int maxPayloadBytes)
    {
        var options = new DocumentProcessingOptions { MaxPayloadBytes = maxPayloadBytes };

        ValidateOptionsResult result = new DocumentProcessingOptionsValidator().Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains("MaxPayloadBytes", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void ClearingFlag_DoesNotFailValidation()
    {
        var options = TestSupport.Options(clearWorkingBuffers: true);

        Assert.True(new DocumentProcessingOptionsValidator().Validate(null, options).Succeeded);
    }

    [Fact]
    public void ProcessorConstructors_RejectInvalidOptions()
    {
        var options = new DocumentProcessingOptions { MaxPayloadBytes = 0 };

        Assert.Throws<InvalidOperationException>(() => new NewArrayDocumentProcessor(options));
        Assert.Throws<InvalidOperationException>(() =>
            new ArrayPoolDocumentProcessor(System.Buffers.ArrayPool<byte>.Shared, options));
    }

    [Fact]
    public void NullPool_IsRejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ArrayPoolDocumentProcessor(null!, TestSupport.Options()));
    }
}
