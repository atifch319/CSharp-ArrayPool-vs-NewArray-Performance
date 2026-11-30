# Temporary buffers, final results, and ArrayPool

This API canonicalizes a document chunk in a temporary working buffer, then copies the canonical bytes into a caller-owned array and checksums that copy. Both processors do the same work. They differ in how they obtain the working buffer.

## What is allocated

| Allocation | `new byte[]` | `ArrayPool<byte>` | Present in both? |
| --- | --- | --- | --- |
| Temporary working buffer | `new byte[input.Length]`, exact size, zero-initialized | `Rent(input.Length)`, length at least the request, reused when a buffer is available | No |
| Final result | `CreateResult` allocates `new byte[length]` | Same `CreateResult` call | Yes |
| Checksum | `uint` on the stack | `uint` on the stack | No heap allocation |
| HTTP input | Base64 decode allocates the caller's payload | Same decode | Yes, and it is outside the microbenchmark |

`ArrayPool` removes the temporary working buffer from the allocator once the pool is warm. It does not remove the final result. A benchmark that returns the canonical bytes still allocates those bytes on both paths.

## Reading the numbers

`ResultAllocationOnly` in the benchmark project performs `CreateResult` and the checksum on an already canonical buffer. It is the shared final-result slice.

The full `NewArray` and `ArrayPool` methods also copy the input and run the transform. Their allocated-byte totals are therefore larger than the result slice by the temporary buffer plus any measurement noise. Subtracting the two totals is an estimate. BenchmarkDotNet does not do that subtraction for you. The `--diagnostics` mode prints a separate thread-local estimate and labels it as such.

## What this sample does not hide

- A fresh `new byte[]` is zero-initialized by the runtime.
- A pool miss also allocates with `new byte[]` internally, so that array starts zeroed. `Rent` is not allocation-free.
- After `Return(clearArray: false)`, a later `Rent` can observe leftover bytes. The processors overwrite the logical span before reading it.
- The rented array can be longer than the request. Bytes past `input.Length` are not part of the document.
- Small or infrequent scratch buffers often cost more in `Rent` / `Return` bookkeeping than they save in GC.
- If the only array you need is the one you return, allocate that array and transform it in place. Pooling plus a second copy is extra work.

## How to measure

- BenchmarkDotNet `[MemoryDiagnoser]` in Release. This is the comparison checked in as a project, not as hardcoded numbers.
- `GC.GetAllocatedBytesForCurrentThread` around the processor only. This excludes other threads and excludes most of the HTTP stack. The diagnostics runner uses it.
- `GC.CollectionCount` for a batch. Counts are process-wide.
- `dotnet-counters monitor --process-id <pid> --counters System.Runtime` against a running API under load. That view mixes JSON, Kestrel, and logging with the processor, so it answers a different question than the microbenchmark.

Allocation rate matters because the GC's cost follows how much garbage is produced per second, how large those objects are, and how long they stay alive. Short-lived small arrays usually show up as gen0 pressure. Arrays whose object size reaches the large object heap are collected less cheaply and are not compacted by default.
