# GC pressure

## Why the rate matters

The GC does not care that a method "allocates an array" in the abstract. It reacts to allocation rate, object size, and lifetime.

- A short-lived small array is usually collected in gen0. Gen0 collections are comparatively cheap, but a hot loop can force them often enough to show up in CPU profiles.
- A long-lived array is promoted. Pooling deliberately keeps buffers alive so they can be rented again. That lowers allocation rate and raises the retained working set.
- A large array can land on the large object heap. The default threshold is 85,000 bytes for the object, not for a payload-size constant in application code. The threshold can be changed with runtime configuration. A `byte[65536]` plus its object header is normally still below that default. A `byte[131072]` is normally above it. `ArrayPool` may round a request up to a larger bucket, so a request that looks "just under" the threshold can still receive an LOH array.
- Both processors allocate the owned result with `new byte[length]`. At 128 KB that result is typically an LOH allocation even when the temporary buffer comes from the pool. Pooling avoids a second LOH allocation; it does not make the result free.

## What the benchmark measures

`[MemoryDiagnoser]` reports allocated bytes per operation and gen0, gen1, and gen2 collections. BenchmarkDotNet expresses collection counts per 1,000 operations. A zero in that column means no collection was observed for that generation during the measured iterations. It does not prove a different workload would also stay at zero.

The benchmark process enables server GC so it is closer to the ASP.NET Core host started by `dotnet run`. Integration tests run inside the test host, which does not use that setting. Do not compare those processes as if they were the same GC.

## What a counter session measures

For a running API:

```text
dotnet-counters monitor --process-id <pid> --counters System.Runtime
```

Useful series include `alloc-rate`, `gc-heap-size`, `gen-0-gc-count`, `gen-1-gc-count`, `gen-2-gc-count`, and `loh-size`. They describe the whole process. HTTP parsing, Base64 decoding, and logging are included. Use a load test when you want that view. Use the benchmark project when you want the processor alone.

This repository's validation run does not attach `dotnet-counters`. A benchmark process exits as soon as the job finishes, which is a poor target for an interactive counter session.

## Pooling and retention

A warm pool can cut gen0 allocations of the temporary buffer. The arrays stay in the pool until the pool trims them, so a spike of concurrent large rents can leave a larger heap afterward. That tradeoff is workload-specific. Measure both allocation rate and working set before keeping a pool on a hot path.
