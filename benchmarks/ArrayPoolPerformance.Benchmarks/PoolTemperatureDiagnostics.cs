using System.Buffers;
using System.Diagnostics;
using System.Runtime;
using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Models;
using ArrayPoolPerformance.Api.Services;

namespace ArrayPoolPerformance.Benchmarks;

/// <summary>
/// Single-process observations. These are not BenchmarkDotNet results.
/// A rented array is zeroed when the pool allocates it. It can contain old data only after it has been returned and rented again.
/// </summary>
internal static class PoolTemperatureDiagnostics
{
    private static readonly int[] Sizes = [256, 4 * 1024, 64 * 1024, 128 * 1024];

    public static void Run()
    {
        Console.WriteLine("OBSERVATION, NOT A BENCHMARKDOTNET RESULT");
        Console.WriteLine($"Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"OS: {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        Console.WriteLine($"Process architecture: {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine($"Processor count: {Environment.ProcessorCount}");
        Console.WriteLine($"Server GC: {GCSettings.IsServerGC}");
        Console.WriteLine($"LOH threshold is a runtime setting. The default is 85,000 bytes and can be changed.");
        Console.WriteLine();

        WarmJit();
        MeasureControlledPool();
        MeasureSharedPool();
        MeasureAllocationSplit();
        MeasureCollectionDeltas();
        MeasureConcurrentCalls();
    }

    private static void WarmJit()
    {
        var pool = ArrayPool<byte>.Create();
        foreach (int size in Sizes)
        {
            byte[] rented = pool.Rent(size);
            rented[0] = 1;
            pool.Return(rented, clearArray: false);
        }

        byte[] shared = ArrayPool<byte>.Shared.Rent(16);
        ArrayPool<byte>.Shared.Return(shared, clearArray: false);
    }

    private static void MeasureControlledPool()
    {
        Console.WriteLine("Cold and warm ArrayPool<byte>.Create()");
        Console.WriteLine("Each trial uses a new pool. The first Rent can allocate the buffer and bucket storage.");
        Console.WriteLine("A later Rent can return the same array and allocate nothing. That is not a guarantee for every size or for Shared under contention.");
        foreach (int size in Sizes)
        {
            for (int trial = 1; trial <= 3; trial++)
            {
                var pool = ArrayPool<byte>.Create();
                long before = GC.GetAllocatedBytesForCurrentThread();
                byte[] first = pool.Rent(size);
                long cold = GC.GetAllocatedBytesForCurrentThread() - before;
                int capacity = first.Length;
                first[0] = 1;
                pool.Return(first, clearArray: false);

                int zeroAlloc = 0;
                int sameAsFirst = 0;
                for (int i = 0; i < 10; i++)
                {
                    before = GC.GetAllocatedBytesForCurrentThread();
                    byte[] rented = pool.Rent(size);
                    long delta = GC.GetAllocatedBytesForCurrentThread() - before;
                    if (delta == 0)
                    {
                        zeroAlloc++;
                    }

                    if (ReferenceEquals(rented, first))
                    {
                        sameAsFirst++;
                    }

                    pool.Return(rented, clearArray: false);
                }

                Console.WriteLine(
                    $"  size {size,6} trial {trial}: first Rent allocated {cold,8} bytes, capacity {capacity,6}; later zero-allocation rents {zeroAlloc}/10; same reference as first {sameAsFirst}/10");
            }
        }

        Console.WriteLine();
    }

    private static void MeasureSharedPool()
    {
        Console.WriteLine("ArrayPool<byte>.Shared in this process, after a 16-byte warmup rent.");
        Console.WriteLine("Shared is process-wide. A zero-byte second Rent means this thread reused a buffer. It does not mean Rent never allocates.");
        foreach (int size in Sizes)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            byte[] first = ArrayPool<byte>.Shared.Rent(size);
            long firstBytes = GC.GetAllocatedBytesForCurrentThread() - before;
            int capacity = first.Length;
            first[0] = 1;
            ArrayPool<byte>.Shared.Return(first, clearArray: false);

            before = GC.GetAllocatedBytesForCurrentThread();
            byte[] second = ArrayPool<byte>.Shared.Rent(size);
            long secondBytes = GC.GetAllocatedBytesForCurrentThread() - before;
            bool same = ReferenceEquals(first, second);
            ArrayPool<byte>.Shared.Return(second, clearArray: true);

            Console.WriteLine(
                $"  size {size,6}: first Rent {firstBytes,8} bytes, capacity {capacity,6}; second Rent {secondBytes,8} bytes; same reference {same}");
        }

        Console.WriteLine();
    }

    private static void MeasureAllocationSplit()
    {
        Console.WriteLine("Allocation split on this thread, after one unmeasured warmup call per action.");
        Console.WriteLine("Byte counts include array-object overhead. Result-only is the shared final copy plus the checksum.");
        Console.WriteLine("The new-array path also allocates the temporary working array. A warm pool should stay near the result-only figure when it reuses.");
        var options = new DocumentProcessingOptions();
        var fresh = new NewArrayDocumentProcessor(options);
        var pooled = new ArrayPoolDocumentProcessor(ArrayPool<byte>.Shared, options);
        pooled.Process(DeterministicPayload.Create(256));

        foreach (int size in Sizes)
        {
            byte[] payload = DeterministicPayload.Create(size);
            byte[] canonical = fresh.Process(payload).TransformedPayload;
            int iterations = size <= 4096 ? 1000 : 100;

            long newArray = Measure(() => Sink(fresh.Process(payload)), iterations);
            long warmPool = Measure(() => Sink(pooled.Process(payload)), iterations);
            long resultOnly = Measure(() =>
            {
                byte[] owned = DocumentCanonicalizer.CreateResult(canonical);
                return Sink(owned, DocumentCanonicalizer.ComputeChecksum(owned));
            }, iterations);

            Console.WriteLine(
                $"  size {size,6} iterations {iterations,4}: new-array {PerCall(newArray, iterations),6} bytes/call; warm pool {PerCall(warmPool, iterations),6} bytes/call; result-only {PerCall(resultOnly, iterations),6} bytes/call");
            Console.WriteLine(
                $"    estimate of extra bytes/call on the new-array path (new-array minus result-only): {PerCall(newArray - resultOnly, iterations)}");
            Console.WriteLine(
                $"    estimate of extra bytes/call on the warm pool path (warm pool minus result-only): {PerCall(warmPool - resultOnly, iterations)}");
        }

        Console.WriteLine("These estimates are thread-local allocation deltas, not BenchmarkDotNet statistics.");
        Console.WriteLine();
    }

    private static void MeasureCollectionDeltas()
    {
        Console.WriteLine("Process-wide GC.CollectionCount deltas. Other threads can contribute. This is not MemoryDiagnoser output.");
        var options = new DocumentProcessingOptions();
        var fresh = new NewArrayDocumentProcessor(options);
        var pooled = new ArrayPoolDocumentProcessor(ArrayPool<byte>.Shared, options);
        foreach (int size in new[] { 256, 128 * 1024 })
        {
            byte[] payload = DeterministicPayload.Create(size);
            int iterations = size == 256 ? 20_000 : 200;
            pooled.Process(payload);
            fresh.Process(payload);

            PrintCollections($"new-array {size}", iterations, () => Sink(fresh.Process(payload)));
            PrintCollections($"warm pool {size}", iterations, () => Sink(pooled.Process(payload)));
        }

        Console.WriteLine();
    }

    private static void MeasureConcurrentCalls()
    {
        Console.WriteLine("Concurrent ArrayPool<byte>.Shared calls: 4 workers x 100 iterations of a 4 KB payload.");
        Console.WriteLine("Elapsed time and process-wide allocated bytes include thread-pool noise and the owned result. This is a correctness and rough-cost check.");
        byte[] payload = DeterministicPayload.Create(4 * 1024);
        var options = new DocumentProcessingOptions();
        var fresh = new NewArrayDocumentProcessor(options);
        var pooled = new ArrayPoolDocumentProcessor(ArrayPool<byte>.Shared, options);
        uint expected = fresh.Process(payload).Checksum;
        int mismatches = 0;

        long before = GC.GetTotalAllocatedBytes(precise: true);
        var clock = Stopwatch.StartNew();
        Parallel.For(0, 4, _ =>
        {
            for (int i = 0; i < 100; i++)
            {
                if (pooled.Process(payload).Checksum != expected)
                {
                    Interlocked.Increment(ref mismatches);
                }
            }
        });
        clock.Stop();
        long allocated = GC.GetTotalAllocatedBytes(precise: true) - before;
        Console.WriteLine($"  mismatches {mismatches}; elapsed {clock.ElapsedMilliseconds} ms; process-allocated bytes {allocated}");
        Console.WriteLine();
    }

    private static void PrintCollections(string label, int iterations, Func<int> action)
    {
        action();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        int gen0 = GC.CollectionCount(0);
        int gen1 = GC.CollectionCount(1);
        int gen2 = GC.CollectionCount(2);
        for (int i = 0; i < iterations; i++)
        {
            action();
        }

        Console.WriteLine(
            $"  {label}: iterations {iterations}, gen0 +{GC.CollectionCount(0) - gen0}, gen1 +{GC.CollectionCount(1) - gen1}, gen2 +{GC.CollectionCount(2) - gen2}");
    }

    private static long Measure(Func<int> action, int iterations)
    {
        action();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        int sink = 0;
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            sink ^= action();
        }

        long end = GC.GetAllocatedBytesForCurrentThread();
        if (sink == int.MinValue)
        {
            Console.WriteLine(sink);
        }

        return end - start;
    }

    private static int Sink(in DocumentProcessResult result)
    {
        return Sink(result.TransformedPayload, result.Checksum);
    }

    private static int Sink(byte[] owned, uint checksum)
    {
        int mixed = (int)checksum ^ owned.Length;
        if (owned.Length > 0)
        {
            mixed ^= owned[0] ^ owned[^1];
        }

        return mixed;
    }

    private static long PerCall(long total, int iterations)
    {
        return total / iterations;
    }
}
