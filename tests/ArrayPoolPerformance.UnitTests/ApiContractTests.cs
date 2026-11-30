using System.Reflection;
using ArrayPoolPerformance.Api.Dtos;
using ArrayPoolPerformance.Api.Models;
using ArrayPoolPerformance.Api.Services;

namespace ArrayPoolPerformance.UnitTests;

public sealed class ApiContractTests
{
    [Fact]
    public void ResponseDto_ExposesOnlyChecksumLengthsAndMode()
    {
        string[] names = typeof(DocumentProcessResponse)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(["Checksum", "InputLength", "ProcessingMode", "ResultLength"], names);
        Assert.DoesNotContain(
            typeof(DocumentProcessResponse).GetProperties(),
            property => property.PropertyType == typeof(byte[]));
    }

    [Fact]
    public void EquivalentPayloads_ProduceEquivalentResponsesExceptMode()
    {
        byte[] input = DeterministicPayload.Create(48);
        var options = TestSupport.Options();
        DocumentProcessResult fresh = new NewArrayDocumentProcessor(options).Process(input);
        DocumentProcessResult pooled = new ArrayPoolDocumentProcessor(new TrackingArrayPool(), options).Process(input);

        DocumentProcessResponse left = DocumentResponses.FromResult(fresh);
        DocumentProcessResponse right = DocumentResponses.FromResult(pooled);

        Assert.Equal(left.Checksum, right.Checksum);
        Assert.Equal(left.InputLength, right.InputLength);
        Assert.Equal(left.ResultLength, right.ResultLength);
        Assert.Equal("new-array", left.ProcessingMode);
        Assert.Equal("array-pool", right.ProcessingMode);
        Assert.Equal(8, left.Checksum.Length);
    }

    [Fact]
    public void KnownVector_ResponseDoesNotContainPayloadBytes()
    {
        DocumentProcessResult result = new NewArrayDocumentProcessor(TestSupport.Options())
            .Process(new byte[] { 1, 2, 3, 4 });
        DocumentProcessResponse response = DocumentResponses.FromResult(result);
        string rendered = $"{response.Checksum}|{response.InputLength}|{response.ResultLength}|{response.ProcessingMode}";

        Assert.Equal("73477A25", response.Checksum);
        Assert.DoesNotContain("AQIDBA", rendered, StringComparison.Ordinal);
    }
}
