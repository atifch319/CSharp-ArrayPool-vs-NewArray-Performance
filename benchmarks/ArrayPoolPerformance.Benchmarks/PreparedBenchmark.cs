using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Models;
using ArrayPoolPerformance.Api.Services;
using System.Buffers;

namespace ArrayPoolPerformance.Benchmarks;

internal sealed class PreparedBenchmark
{
    private int _sink;

    public PreparedBenchmark(int size)
    {
        Size = size;
        Payload = DeterministicPayload.Create(size);
        var plain = new DocumentProcessingOptions();
        var clearing = new DocumentProcessingOptions { ClearWorkingBuffers = true };
        NewArray = new NewArrayDocumentProcessor(plain);
        Pool = new ArrayPoolDocumentProcessor(ArrayPool<byte>.Shared, plain);
        PoolClearing = new ArrayPoolDocumentProcessor(ArrayPool<byte>.Shared, clearing);

        DocumentProcessResult fresh = NewArray.Process(Payload);
        DocumentProcessResult pooled = Pool.Process(Payload);
        DocumentProcessResult cleared = PoolClearing.Process(Payload);
        if (fresh.Checksum != pooled.Checksum
            || fresh.Checksum != cleared.Checksum
            || !fresh.TransformedPayload.AsSpan().SequenceEqual(pooled.TransformedPayload)
            || !fresh.TransformedPayload.AsSpan().SequenceEqual(cleared.TransformedPayload))
        {
            throw new InvalidOperationException($"The two processors produced different results at {size} bytes.");
        }

        Canonical = fresh.TransformedPayload;
    }

    public int Size { get; }

    public byte[] Payload { get; }

    public byte[] Canonical { get; }

    public NewArrayDocumentProcessor NewArray { get; }

    public ArrayPoolDocumentProcessor Pool { get; }

    public ArrayPoolDocumentProcessor PoolClearing { get; }

    public int Consume(in DocumentProcessResult result)
    {
        return ConsumeOwned(result.TransformedPayload, result.Checksum);
    }

    public int ConsumeResultOnly()
    {
        byte[] owned = DocumentCanonicalizer.CreateResult(Canonical);
        uint checksum = DocumentCanonicalizer.ComputeChecksum(owned);
        return ConsumeOwned(owned, checksum);
    }

    private int ConsumeOwned(byte[] owned, uint checksum)
    {
        int mixed = (int)checksum ^ owned.Length;
        if (owned.Length > 0)
        {
            mixed ^= owned[0] ^ owned[^1];
        }

        _sink = mixed;
        return _sink;
    }
}
