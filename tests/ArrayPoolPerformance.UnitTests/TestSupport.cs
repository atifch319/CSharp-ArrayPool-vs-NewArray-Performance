using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Models;

namespace ArrayPoolPerformance.UnitTests;

internal static class TestSupport
{
    public static DocumentProcessingOptions Options(
        int maxPayloadBytes = DocumentProcessingOptions.DefaultMaxPayloadBytes,
        bool clearWorkingBuffers = false)
    {
        return new DocumentProcessingOptions
        {
            MaxPayloadBytes = maxPayloadBytes,
            ClearWorkingBuffers = clearWorkingBuffers
        };
    }

    public static void AssertBusinessEqual(DocumentProcessResult expected, DocumentProcessResult actual)
    {
        Assert.Equal(expected.InputLength, actual.InputLength);
        Assert.Equal(expected.ResultLength, actual.ResultLength);
        Assert.Equal(expected.Checksum, actual.Checksum);
        Assert.Equal(expected.TransformedPayload, actual.TransformedPayload);
    }
}
