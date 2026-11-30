using ArrayPoolPerformance.Api.Dtos;
using ArrayPoolPerformance.Api.Models;
using ArrayPoolPerformance.Api.Services;

namespace ArrayPoolPerformance.UnitTests;

public sealed class DocumentProcessorTests
{
    private static readonly byte[] KnownInput = [1, 2, 3, 4];
    private static readonly byte[] KnownCanonical = [36, 100, 164, 228];
    private const uint KnownChecksum = 0x73477A25;
    private const uint EmptyChecksum = 0x811C9DC5;

    [Fact]
    public void Canonicalizer_KnownVector_MatchesHandCalculatedResult()
    {
        byte[] buffer = [1, 2, 3, 4];
        DocumentCanonicalizer.TransformInPlace(buffer);

        Assert.Equal(KnownCanonical, buffer);
        Assert.Equal(KnownChecksum, DocumentCanonicalizer.ComputeChecksum(buffer));

        byte[] owned = DocumentCanonicalizer.CreateResult(buffer);
        Assert.NotSame(buffer, owned);
        owned[0] = 0;
        Assert.Equal(36, buffer[0]);
    }

    [Fact]
    public void NewArray_KnownVector_ReturnsOwnedCanonicalBytes()
    {
        var processor = new NewArrayDocumentProcessor(TestSupport.Options());
        DocumentProcessResult result = processor.Process(KnownInput);

        Assert.Equal(ProcessingMode.NewArray, result.Mode);
        Assert.Equal(4, result.InputLength);
        Assert.Equal(4, result.ResultLength);
        Assert.Equal(KnownCanonical, result.TransformedPayload);
        Assert.Equal(KnownChecksum, result.Checksum);
        Assert.Equal(KnownInput, new byte[] { 1, 2, 3, 4 });
    }

    [Fact]
    public void ArrayPool_KnownVector_MatchesNewArray()
    {
        var options = TestSupport.Options();
        var pool = new TrackingArrayPool();
        var pooled = new ArrayPoolDocumentProcessor(pool, options);
        var fresh = new NewArrayDocumentProcessor(options);

        DocumentProcessResult actual = pooled.Process(KnownInput);
        DocumentProcessResult expected = fresh.Process(KnownInput);

        Assert.Equal(ProcessingMode.ArrayPool, actual.Mode);
        TestSupport.AssertBusinessEqual(expected, actual);
        Assert.Equal(1, pool.RentCount);
        Assert.Equal(1, pool.ReturnCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(32)]
    [InlineData(100)]
    [InlineData(256)]
    [InlineData(4096)]
    [InlineData(65536)]
    [InlineData(85000)]
    [InlineData(131072)]
    public void BothProcessors_Agree_AcrossEmptySmallMediumAndLargeInputs(int length)
    {
        byte[] input = DeterministicPayload.Create(length);
        byte[] unchanged = DeterministicPayload.Create(length);
        var options = TestSupport.Options();
        var pool = new TrackingArrayPool(oversize: true);
        var pooled = new ArrayPoolDocumentProcessor(pool, options);
        var fresh = new NewArrayDocumentProcessor(options);

        DocumentProcessResult left = fresh.Process(input);
        DocumentProcessResult right = pooled.Process(input);

        Assert.Equal(unchanged, input);
        Assert.Equal(ProcessingMode.NewArray, left.Mode);
        Assert.Equal(ProcessingMode.ArrayPool, right.Mode);
        Assert.Equal(length, right.InputLength);
        Assert.Equal(length, right.ResultLength);
        Assert.Equal(length, right.TransformedPayload.Length);
        TestSupport.AssertBusinessEqual(left, right);
        Assert.Equal(1, pool.RentCount);
        Assert.Equal(1, pool.ReturnCount);
        Assert.Equal(0, pool.Outstanding);
        Assert.Equal(0, pool.DoubleReturnCount);
        Assert.True(pool.LastTailPreserved);
        Assert.False(pool.LastClearArray);

        if (length == 0)
        {
            Assert.Empty(right.TransformedPayload);
            Assert.Equal(EmptyChecksum, right.Checksum);
            Assert.Equal(0, pool.LastRentedCapacity);
            return;
        }

        Assert.Equal(length + 64, pool.LastRentedCapacity);
        Assert.Equal(length, pool.LastRequestedLength);
        Assert.NotSame(input, right.TransformedPayload);
        Assert.NotNull(pool.LastReturnedArray);
        Assert.NotSame(pool.LastReturnedArray, right.TransformedPayload);
        Assert.Equal(TrackingArrayPool.PoisonFill, pool.LastReturnedArray[0]);
        Assert.NotEqual(TrackingArrayPool.PoisonFill, right.TransformedPayload[0]);
    }

    [Fact]
    public void EmptyInput_HasStableFnvOffsetChecksum()
    {
        var processor = new NewArrayDocumentProcessor(TestSupport.Options());
        DocumentProcessResult result = processor.Process(ReadOnlySpan<byte>.Empty);

        Assert.Empty(result.TransformedPayload);
        Assert.Equal(0, result.InputLength);
        Assert.Equal(0, result.ResultLength);
        Assert.Equal(EmptyChecksum, result.Checksum);
        Assert.Equal(DocumentCanonicalizer.FnvOffsetBasis, result.Checksum);
    }

    [Fact]
    public void SharedPoolProcessor_MatchesNewArray_WithoutInspectingPoolInternals()
    {
        byte[] input = DeterministicPayload.Create(128);
        var options = TestSupport.Options();
        var pooled = new ArrayPoolDocumentProcessor(System.Buffers.ArrayPool<byte>.Shared, options);
        var fresh = new NewArrayDocumentProcessor(options);

        TestSupport.AssertBusinessEqual(fresh.Process(input), pooled.Process(input));
    }
}
