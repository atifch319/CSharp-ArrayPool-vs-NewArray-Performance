# ArrayPool vs new byte[]

A .NET 11 / C# 15 Web API that processes a document chunk twice: once with a fresh `byte[]`, and once with `ArrayPool<byte>`. The business result is the same. The lesson is when a reused temporary buffer reduces allocation pressure, and when a normal array is the simpler choice.

`ArrayPool<T>` is a long-standing type in `System.Buffers`. It is not a C# 15 language feature, and .NET 11 did not introduce it. This repository uses .NET 11 and C# 15 as the platform the sample runs on.

> Reuse buffers when measurement justifies the complexity.

## The allocation problem

`POST /api/documents/process/new-array` and `POST /api/documents/process/array-pool` accept a Base64 document and canonicalize it.

The operation is deliberately small and deterministic:

1. Copy the caller's bytes into a temporary working buffer. The caller's array is left unchanged.
2. Mix each byte with its index and rotate it left by one (`DocumentCanonicalizer.TransformInPlace`).
3. Copy the canonical bytes into a new array the caller owns (`CreateResult`).
4. Compute an FNV-1a 32-bit checksum of that owned array.

The HTTP response contains the checksum, the input length, the result length, and the processing mode (`new-array` or `array-pool`). It does not contain document bytes. The controller logs those same fields.

A 4-byte functional example, not a benchmark, is Base64 `AQIDBA==` (`01 02 03 04`). Both modes return checksum `73477A25`, input length 4, and result length 4.

The temporary buffer exists because the input must not be mutated and the working memory cannot be returned to the caller. The owned result exists because the caller has to keep the canonical bytes after the working buffer is released. If your method can transform the single array it returns, or if it returns only the checksum, measure that shape separately. This sample keeps both allocations so the comparison stays honest.

## How `new byte[]` behaves

`NewArrayDocumentProcessor` allocates `new byte[input.Length]` on every call. The array is exact and zero-initialized. The garbage collector owns it. There is nothing to return to a pool. Repeated calls raise the allocation rate. The GC impact depends on that rate, the object size, how long the array stays alive, and what else the process is doing.

## How `ArrayPool<byte>` behaves

`ArrayPoolDocumentProcessor` rents from an injected pool. The API uses `ArrayPool<byte>.Shared`.

- `Rent` returns an array whose length is at least the requested length.
- The array can be longer than the document. Only `AsSpan(0, input.Length)` is in bounds for this operation.
- A newly allocated array is zeroed by the runtime. A reused array can still hold bytes from the previous renter unless that renter passed `clearArray: true`.
- `Return` gives the array back. The pool may reuse it.
- `Rent` allocates when no suitable buffer is available. A warm pool often avoids that allocation and is not required to.
- Pooling can be slower once `Rent`, `Return`, clearing, and the final copy are included.

The rented array is returned in `finally`. The method returns the owned copy, never the rented array.

```mermaid
flowchart TD
    A[REQUEST] --> B[TEMPORARY BUFFER]
    B --> C["new byte[]"]
    C --> D[New allocation]
    D --> E[GC manages array]
    B --> F["ArrayPool.Rent()"]
    F --> G[Reuse if available]
    G --> H[Process data]
    H --> I[Return buffer]
```

## Comparison

| Scenario | `new byte[]` | `ArrayPool<byte>` |
| --- | --- | --- |
| Allocation | Exact new array on every call, zero-initialized | `Rent` reuses a buffer when one is available and allocates when it is not. Capacity can exceed the request |
| Ownership | The GC owns the temporary array. The caller owns the result array | The temporary array must be returned once. The caller owns a separate result array |
| GC impact | Raises allocation rate. Small short-lived arrays tend to create gen0 work. Large arrays can reach the large object heap | Can remove the temporary allocation after warmup and can retain those arrays in the pool |
| Tradeoff | Simple, and often the right choice for small or rare work | Useful when a profile shows temporary-buffer pressure and the `try` / `finally` stays local |

## Cold and warm pools

The first `Rent` for a size can allocate. After `Return`, a later `Rent` on that pool often receives the same array and allocates nothing. Concurrent callers can miss the per-thread cache and allocate anyway. `ArrayPool<byte>.Shared` is safe to call from many threads; safety is not the same thing as zero allocation.

BenchmarkDotNet tables in this project are warm-pool measurements: GlobalSetup rents once, then warmup runs before the timed iterations. Cold and warm observations are printed by the diagnostics command below and are not mixed into the BenchmarkDotNet table.

## Running the Web API

```text
dotnet run --project src/ArrayPoolPerformance.Api
```

The development profile listens on `http://localhost:5088`.

```text
curl -X POST http://localhost:5088/api/documents/process/array-pool -H "Content-Type: application/json" -d "{\"contentBase64\":\"AQIDBA==\"}"
```

The default decoded-payload limit is 1 MiB (`DocumentProcessing:MaxPayloadBytes`), with a hard ceiling of 8 MiB. `ClearWorkingBuffers` defaults to `false`. Invalid Base64 is HTTP 400. An oversized document is HTTP 413. HTTP latency includes JSON and Base64 and is not the microbenchmark result.

## Running the tests

```text
dotnet test
```

Unit tests cover the known vector, empty input, small, medium, and large inputs, logical length, oversized rentals, exceptions, cancellation, a single `Return`, clearing, result validity after `Return`, concurrent calls, response shape, and option validation. Integration tests use `Microsoft.AspNetCore.Mvc.Testing` for both routes, equivalent results, rejected payloads, the size limit, status codes, log redaction, service registration, and invalid configuration. Tests do not assert timings.

## Running BenchmarkDotNet

```text
dotnet run -c Release --project benchmarks/ArrayPoolPerformance.Benchmarks
dotnet run -c Release --project benchmarks/ArrayPoolPerformance.Benchmarks -- --diagnostics
```

The benchmark project compares:

| Class | Size | Why it is included |
| --- | --- | --- |
| `SmallBuffer_256` | 256 bytes | Small temporary buffer |
| `MediumBuffer_4KB` | 4 KB | Typical chunk |
| `LargeBuffer_64KB` | 64 KB | Large, and usually still below the default 85,000-byte LOH threshold |
| `LohSizedBuffer_128KB` | 128 KB | Object size usually above that default threshold |
| `ClearCost_4KB`, `ClearCost_128KB` | 4 KB and 128 KB | Cost of `clearArray: true` |

Each size class reports `NewArray`, `ArrayPool`, and `ResultAllocationOnly`. The benchmark uses Release, server GC, three warmup iterations, six measured iterations, identical payloads, and `[MemoryDiagnoser]`. BenchmarkDotNet 0.15.8 cannot launch its usual out-of-process .NET 11 job (`GetRuntimeVersion` has no moniker for this runtime), so the project uses the in-process emit toolchain. The methods still run on the installed .NET 11 runtime, in the benchmark process. Mean, median, allocated bytes, gen0/gen1/gen2, and the ratio to that class's baseline come from BenchmarkDotNet. Re-run before quoting numbers. Checked-in documentation does not invent them.

Details, including large-object behavior and `dotnet-counters`, are in [docs/AllocationAnalysis.md](docs/AllocationAnalysis.md), [docs/GCPressure.md](docs/GCPressure.md), and [docs/BenchmarkMethodology.md](docs/BenchmarkMethodology.md).

## Exception safety

`Rent` sits immediately before `try` / `finally`. Validation that rejects an oversized span happens before `Rent`, so a rejected call does not need a `Return`. A throwing transform and cancellation after `Rent` still return the buffer. The API registers `ArrayPool<byte>.Shared`. Tests inject `TrackingArrayPool`, which records rent and return without reading `ArrayPool<byte>.Shared` internals.

## Security

`clearArray: true` overwrites the rented array before reuse. It clears the full rented length, so it can cost more than the logical document size. It does not clear the owned result, the caller's input, logs, or unmanaged copies. See [docs/SecurityConsiderations.md](docs/SecurityConsiderations.md).

## When each approach fits

Use `ArrayPool<byte>` when a hot path allocates temporary scratch, you can keep the `Return` next to the `Rent`, and a profile shows the GC cost. Use `new byte[]` when the array is the returned object, the call is rare, the buffer is tiny, or the ownership is hard to audit. The longer discussion is in [docs/ProductionTradeoffs.md](docs/ProductionTradeoffs.md). Ownership rules are in [docs/BufferOwnership.md](docs/BufferOwnership.md).

## Benchmark limitations

Results depend on the CPU, the GC mode, and the runtime. Warm-pool tables hide the first-rent allocation. The final result allocation remains in both full-process methods. Clearing, concurrency, and HTTP are different measurements. A single run is not a universal ranking.

## Documentation

- [Allocation analysis](docs/AllocationAnalysis.md)
- [GC pressure](docs/GCPressure.md)
- [Buffer ownership](docs/BufferOwnership.md)
- [Security considerations](docs/SecurityConsiderations.md)
- [Benchmark methodology](docs/BenchmarkMethodology.md)
- [Production tradeoffs](docs/ProductionTradeoffs.md)

## Official references

- [ArrayPool&lt;T&gt;](https://learn.microsoft.com/en-us/dotnet/api/system.buffers.arraypool-1)
- [ArrayPool&lt;T&gt;.Rent](https://learn.microsoft.com/en-us/dotnet/api/system.buffers.arraypool-1.rent)
- [ArrayPool&lt;T&gt;.Return](https://learn.microsoft.com/en-us/dotnet/api/system.buffers.arraypool-1.return)
- [Garbage collection](https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/)
- [BenchmarkDotNet](https://benchmarkdotnet.org/)

Confirm behavior against the .NET SDK you have installed. `dotnet --info` is the version check for this repository.
