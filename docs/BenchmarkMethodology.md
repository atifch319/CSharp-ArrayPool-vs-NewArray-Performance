# Benchmark methodology

## What is compared

Both sides run `DocumentWork.Complete`:

1. Copy the input into a working span of `input.Length` bytes.
2. Apply `DocumentCanonicalizer.TransformInPlace`.
3. Allocate the owned result with `CreateResult`.
4. Checksum the owned result.

The input arrays are `DeterministicPayload.Create`. A size class uses one array for every method. GlobalSetup rejects the run if the new-array processor and the pool processor disagree.

The return value mixes the checksum with the first and last result bytes, and the checksum walks the whole buffer. That keeps the JIT from deleting the work.

## Job settings

- Configuration: Release.
- Runtime: the installed .NET 11 runtime, server GC, concurrent GC.
- Toolchain: BenchmarkDotNet's in-process emit toolchain. Version 0.15.8 throws `NotImplementedException` from its out-of-process SDK validator because it does not have a .NET 11 runtime moniker. The in-process job still runs the benchmark methods on .NET 11. It shares the host process, so it is less isolated than BenchmarkDotNet's usual separate process.
- Warmup iterations: 3.
- Measured iterations: 6.
- Launch count: 1.
- Diagnoser: BenchmarkDotNet `MemoryDiagnoser`.
- Columns include mean, median, allocated bytes, gen0, gen1, gen2, and the ratio to the baseline method in that class.
- Each size class has its own baseline (`NewArray`, or `ArrayPool_NoClear` for the clearing classes). Ratios are not compared across sizes.

GlobalSetup calls the processors once, which returns a buffer to `ArrayPool<byte>.Shared`. BenchmarkDotNet warmup calls the measured method more times. The published BDN table is a warm-pool result.

## Result allocation

`ResultAllocationOnly` copies an already canonical buffer and checksums the copy. It does not allocate the temporary working buffer and it does not run the transform. Use it to see the shared final-result cost. The full methods do more memory traffic than that slice, so the difference is an interpretation aid rather than a second BenchmarkDotNet column.

## Cold pool, warm pool, and concurrency

`dotnet run -c Release --project benchmarks/ArrayPoolPerformance.Benchmarks -- --diagnostics` prints:

- three trials of `ArrayPool<byte>.Create` per size, with the first `Rent` separated from the next ten
- one `ArrayPool<byte>.Shared` first/second rent per size in that process
- thread-local `GC.GetAllocatedBytesForCurrentThread` totals for the new-array path, the warm pool path, and result-only
- process-wide `GC.CollectionCount` deltas
- a 4-thread correctness check with a rough allocation total

Those prints are labeled as observations. They are not the BenchmarkDotNet summary. `Rent` allocates when the pool has no suitable buffer. A later `Rent` often reuses one. Neither outcome is guaranteed for every size, thread, or process.

## What the numbers are not

- They are not HTTP latency. The benchmark calls the processors directly. Kestrel, JSON, and Base64 are excluded on purpose.
- They are not a claim that `ArrayPool` is faster in every program.
- They are not portable across CPUs, GC modes, or runtimes. Re-run them on the machine you care about.
- They do not use a timing assertion in the unit tests.
- `dotnet-counters` is documented for full-process load tests and is not attached to this microbenchmark.

Run a subset with BenchmarkDotNet arguments, for example:

```text
dotnet run -c Release --project benchmarks/ArrayPoolPerformance.Benchmarks -- --filter *SmallBuffer_256*
```
