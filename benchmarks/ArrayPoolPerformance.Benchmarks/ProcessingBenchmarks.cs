using BenchmarkDotNet.Attributes;

namespace ArrayPoolPerformance.Benchmarks;

/// <summary>
/// Steady-state comparison after GlobalSetup has already rented and returned a buffer of this size.
/// BenchmarkDotNet warmup runs the measured method again before the timed iterations.
/// These numbers describe a warm pool. Cold rent behavior is reported by --diagnostics.
/// ResultAllocationOnly allocates only the caller-owned result and checksums it.
/// </summary>
[MemoryDiagnoser]
[BenchmarkCategory("warm-pool", "256")]
[Config(typeof(BenchmarkConfig))]
public class SmallBuffer_256
{
    private PreparedBenchmark _context = null!;

    [GlobalSetup]
    public void GlobalSetup() => _context = new PreparedBenchmark(256);

    [Benchmark(Baseline = true, Description = "new byte[] working buffer plus owned result")]
    public int NewArray() => _context.Consume(_context.NewArray.Process(_context.Payload));

    [Benchmark(Description = "ArrayPool working buffer plus owned result")]
    public int ArrayPool() => _context.Consume(_context.Pool.Process(_context.Payload));

    [Benchmark(Description = "Owned result allocation and checksum only")]
    public int ResultAllocationOnly() => _context.ConsumeResultOnly();
}

[MemoryDiagnoser]
[BenchmarkCategory("warm-pool", "4KB")]
[Config(typeof(BenchmarkConfig))]
public class MediumBuffer_4KB
{
    private PreparedBenchmark _context = null!;

    [GlobalSetup]
    public void GlobalSetup() => _context = new PreparedBenchmark(4 * 1024);

    [Benchmark(Baseline = true, Description = "new byte[] working buffer plus owned result")]
    public int NewArray() => _context.Consume(_context.NewArray.Process(_context.Payload));

    [Benchmark(Description = "ArrayPool working buffer plus owned result")]
    public int ArrayPool() => _context.Consume(_context.Pool.Process(_context.Payload));

    [Benchmark(Description = "Owned result allocation and checksum only")]
    public int ResultAllocationOnly() => _context.ConsumeResultOnly();
}

[MemoryDiagnoser]
[BenchmarkCategory("warm-pool", "64KB")]
[Config(typeof(BenchmarkConfig))]
public class LargeBuffer_64KB
{
    private PreparedBenchmark _context = null!;

    [GlobalSetup]
    public void GlobalSetup() => _context = new PreparedBenchmark(64 * 1024);

    [Benchmark(Baseline = true, Description = "new byte[] working buffer plus owned result")]
    public int NewArray() => _context.Consume(_context.NewArray.Process(_context.Payload));

    [Benchmark(Description = "ArrayPool working buffer plus owned result")]
    public int ArrayPool() => _context.Consume(_context.Pool.Process(_context.Payload));

    [Benchmark(Description = "Owned result allocation and checksum only")]
    public int ResultAllocationOnly() => _context.ConsumeResultOnly();
}

[MemoryDiagnoser]
[BenchmarkCategory("warm-pool", "128KB")]
[Config(typeof(BenchmarkConfig))]
public class LohSizedBuffer_128KB
{
    private PreparedBenchmark _context = null!;

    [GlobalSetup]
    public void GlobalSetup() => _context = new PreparedBenchmark(128 * 1024);

    [Benchmark(Baseline = true, Description = "new byte[] working buffer plus owned result")]
    public int NewArray() => _context.Consume(_context.NewArray.Process(_context.Payload));

    [Benchmark(Description = "ArrayPool working buffer plus owned result")]
    public int ArrayPool() => _context.Consume(_context.Pool.Process(_context.Payload));

    [Benchmark(Description = "Owned result allocation and checksum only")]
    public int ResultAllocationOnly() => _context.ConsumeResultOnly();
}

[MemoryDiagnoser]
[BenchmarkCategory("clear-policy", "4KB")]
[Config(typeof(BenchmarkConfig))]
public class ClearCost_4KB
{
    private PreparedBenchmark _context = null!;

    [GlobalSetup]
    public void GlobalSetup() => _context = new PreparedBenchmark(4 * 1024);

    [Benchmark(Baseline = true, Description = "Return without clearing")]
    public int ArrayPool_NoClear() => _context.Consume(_context.Pool.Process(_context.Payload));

    [Benchmark(Description = "Return with clearArray true")]
    public int ArrayPool_ClearWorkingBuffers() => _context.Consume(_context.PoolClearing.Process(_context.Payload));
}

[MemoryDiagnoser]
[BenchmarkCategory("clear-policy", "128KB")]
[Config(typeof(BenchmarkConfig))]
public class ClearCost_128KB
{
    private PreparedBenchmark _context = null!;

    [GlobalSetup]
    public void GlobalSetup() => _context = new PreparedBenchmark(128 * 1024);

    [Benchmark(Baseline = true, Description = "Return without clearing")]
    public int ArrayPool_NoClear() => _context.Consume(_context.Pool.Process(_context.Payload));

    [Benchmark(Description = "Return with clearArray true")]
    public int ArrayPool_ClearWorkingBuffers() => _context.Consume(_context.PoolClearing.Process(_context.Payload));
}
