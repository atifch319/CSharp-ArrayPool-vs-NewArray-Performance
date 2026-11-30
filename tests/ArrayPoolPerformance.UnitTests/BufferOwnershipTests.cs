using System.Collections.Concurrent;
using ArrayPoolPerformance.Api.Models;
using ArrayPoolPerformance.Api.Services;

namespace ArrayPoolPerformance.UnitTests;

public sealed class BufferOwnershipTests
{
    [Fact]
    public void OversizedRental_UsesLogicalLengthOnly()
    {
        byte[] input = DeterministicPayload.Create(100);
        var pool = new TrackingArrayPool(oversize: true);
        var options = TestSupport.Options();
        var pooled = new ArrayPoolDocumentProcessor(pool, options);
        var fresh = new NewArrayDocumentProcessor(options);

        DocumentProcessResult result = pooled.Process(input);

        Assert.Equal(100, pool.LastRequestedLength);
        Assert.Equal(164, pool.LastRentedCapacity);
        Assert.Equal(100, result.ResultLength);
        Assert.Equal(100, result.TransformedPayload.Length);
        Assert.True(pool.LastTailPreserved);
        TestSupport.AssertBusinessEqual(fresh.Process(input), result);
    }

    [Fact]
    public void Success_ReturnsTheRentedBufferExactlyOnce()
    {
        var pool = new TrackingArrayPool();
        var processor = new ArrayPoolDocumentProcessor(pool, TestSupport.Options());

        DocumentProcessResult result = processor.Process(DeterministicPayload.Create(64));

        Assert.Equal(64, result.ResultLength);
        Assert.Equal(1, pool.RentCount);
        Assert.Equal(1, pool.ReturnCount);
        Assert.Equal(0, pool.Outstanding);
        Assert.Equal(0, pool.DoubleReturnCount);
        Assert.Equal(0, pool.ForeignReturnCount);
    }

    [Fact]
    public void OwnedResult_StaysValid_WhenReturnedBufferIsPoisoned()
    {
        byte[] input = [1, 2, 3, 4];
        var pool = new TrackingArrayPool(oversize: true);
        var processor = new ArrayPoolDocumentProcessor(pool, TestSupport.Options(clearWorkingBuffers: false));

        DocumentProcessResult result = processor.Process(input);

        Assert.Equal(new byte[] { 36, 100, 164, 228 }, result.TransformedPayload);
        Assert.Equal(0x73477A25u, result.Checksum);
        Assert.NotNull(pool.LastReturnedArray);
        Assert.NotSame(pool.LastReturnedArray, result.TransformedPayload);
        Assert.All(pool.LastReturnedArray, static value => Assert.Equal(TrackingArrayPool.PoisonFill, value));
    }

    [Fact]
    public void ClearWorkingBuffers_ZeroesRentedArray_AndKeepsOwnedResult()
    {
        byte[] input = [1, 2, 3, 4];
        var pool = new TrackingArrayPool(oversize: true);
        var processor = new ArrayPoolDocumentProcessor(pool, TestSupport.Options(clearWorkingBuffers: true));

        DocumentProcessResult result = processor.Process(input);

        Assert.True(pool.LastClearArray);
        Assert.True(pool.LastTailPreserved);
        Assert.Equal(new byte[] { 36, 100, 164, 228 }, result.TransformedPayload);
        Assert.NotNull(pool.LastReturnedArray);
        Assert.All(pool.LastReturnedArray, static value => Assert.Equal(0, value));
        Assert.Equal(1, pool.ReturnCount);
    }

    [Fact]
    public void ClearWorkingBuffers_OnNewArray_DoesNotEraseOwnedResult()
    {
        var processor = new NewArrayDocumentProcessor(TestSupport.Options(clearWorkingBuffers: true));

        DocumentProcessResult result = processor.Process(new byte[] { 1, 2, 3, 4 });

        Assert.Equal(new byte[] { 36, 100, 164, 228 }, result.TransformedPayload);
        Assert.Equal(0x73477A25u, result.Checksum);
    }

    [Fact]
    public void TransformException_ReturnsRentedBufferExactlyOnce()
    {
        var pool = new TrackingArrayPool();
        var processor = new ArrayPoolDocumentProcessor(pool, TestSupport.Options());

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            processor.Process(
                DeterministicPayload.Create(32),
                _ => throw new InvalidOperationException("canonicalization failed"),
                CancellationToken.None));

        Assert.Equal("canonicalization failed", ex.Message);
        Assert.Equal(1, pool.RentCount);
        Assert.Equal(1, pool.ReturnCount);
        Assert.Equal(0, pool.Outstanding);
        Assert.Equal(0, pool.DoubleReturnCount);
    }

    [Fact]
    public void NewArray_TransformException_Propagates()
    {
        var processor = new NewArrayDocumentProcessor(TestSupport.Options());

        Assert.Throws<InvalidOperationException>(() =>
            processor.Process(
                DeterministicPayload.Create(8),
                _ => throw new InvalidOperationException("canonicalization failed"),
                CancellationToken.None));
    }

    [Fact]
    public void CancellationDuringTransform_ReturnsRentedBufferExactlyOnce()
    {
        var pool = new TrackingArrayPool();
        var processor = new ArrayPoolDocumentProcessor(pool, TestSupport.Options());

        Assert.Throws<OperationCanceledException>(() =>
            processor.Process(
                DeterministicPayload.Create(16),
                _ => throw new OperationCanceledException(),
                CancellationToken.None));

        Assert.Equal(1, pool.RentCount);
        Assert.Equal(1, pool.ReturnCount);
        Assert.Equal(0, pool.Outstanding);
    }

    [Fact]
    public void CancellationBeforeWork_DoesNotRent()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var pool = new TrackingArrayPool();
        var processor = new ArrayPoolDocumentProcessor(pool, TestSupport.Options());

        Assert.Throws<OperationCanceledException>(() => processor.Process(new byte[16], source.Token));
        Assert.Equal(0, pool.RentCount);
        Assert.Equal(0, pool.ReturnCount);
    }

    [Fact]
    public void OversizedInput_IsRejectedBeforeRent()
    {
        var pool = new TrackingArrayPool();
        var processor = new ArrayPoolDocumentProcessor(pool, TestSupport.Options(maxPayloadBytes: 16));

        PayloadTooLargeException ex = Assert.Throws<PayloadTooLargeException>(() => processor.Process(new byte[17]));

        Assert.Equal(17, ex.ActualLength);
        Assert.Equal(16, ex.MaxPayloadBytes);
        Assert.Equal(0, pool.RentCount);
        Assert.Equal(0, pool.ReturnCount);
    }

    [Fact]
    public void OversizedInput_IsRejectedBeforeNewArrayAllocationPath()
    {
        var processor = new NewArrayDocumentProcessor(TestSupport.Options(maxPayloadBytes: 8));

        Assert.Throws<PayloadTooLargeException>(() => processor.Process(new byte[9]));
    }

    [Fact]
    public void ConcurrentCalls_MatchAndReturnEveryBuffer()
    {
        const int workers = 8;
        const int perWorker = 25;
        byte[] payload = DeterministicPayload.Create(1024);
        var options = TestSupport.Options();
        var pool = new TrackingArrayPool(oversize: true);
        var processor = new ArrayPoolDocumentProcessor(pool, options);
        DocumentProcessResult expected = new NewArrayDocumentProcessor(options).Process(payload);
        var failures = new ConcurrentQueue<string>();

        Parallel.For(0, workers, worker =>
        {
            for (int i = 0; i < perWorker; i++)
            {
                DocumentProcessResult actual = processor.Process(payload);
                if (actual.Checksum != expected.Checksum
                    || actual.ResultLength != expected.ResultLength
                    || !actual.TransformedPayload.AsSpan().SequenceEqual(expected.TransformedPayload))
                {
                    failures.Enqueue($"worker {worker} iteration {i}");
                }
            }
        });

        Assert.Empty(failures);
        Assert.Equal(workers * perWorker, pool.RentCount);
        Assert.Equal(pool.RentCount, pool.ReturnCount);
        Assert.Equal(0, pool.Outstanding);
        Assert.Equal(0, pool.DoubleReturnCount);
        Assert.Equal(0, pool.ForeignReturnCount);
    }

    [Fact]
    public void TrackingPool_RejectsDoubleReturnAndForeignArray()
    {
        var pool = new TrackingArrayPool(oversize: false);
        byte[] rented = pool.Rent(8);
        pool.Return(rented);

        Assert.Throws<InvalidOperationException>(() => pool.Return(rented));
        Assert.Equal(1, pool.DoubleReturnCount);

        Assert.Throws<InvalidOperationException>(() => pool.Return(new byte[8]));
        Assert.Equal(1, pool.ForeignReturnCount);
    }
}
