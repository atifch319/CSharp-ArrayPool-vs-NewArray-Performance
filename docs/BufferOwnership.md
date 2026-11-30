# Buffer ownership

`ArrayPool<T>.Rent` lends an array. The caller owns it only until `Return`. After `Return`, the pool may hand that same array to someone else.

The processors in this repository follow one rule: the rented array is scratch space. `CreateResult` allocates a different array, and the `finally` block returns the rented one. Tests poison or clear the rented array inside the test pool's `Return` and then check that the caller's result still matches.

## Correct pattern

```csharp
byte[] rented = pool.Rent(input.Length);
try
{
    Span<byte> working = rented.AsSpan(0, input.Length);
    input.CopyTo(working);
    TransformInPlace(working);
    return CreateResult(working);
}
finally
{
    pool.Return(rented, clearArray: clearWorkingBuffers);
}
```

Size checks and cancellation that happen before `Rent` do not need a `Return`. Anything that happens after `Rent`, including a transform exception or cancellation, still passes through `finally`.

## Incorrect patterns

The following snippets are documentation only. They are not compiled into the application.

1. Forgetting to return the buffer. The pool cannot reuse it, so the array behaves like an ordinary allocation that also pins a pool slot.

```csharp
byte[] rented = pool.Rent(input.Length);
input.CopyTo(rented);
return CreateResult(rented.AsSpan(0, input.Length));
```

2. Using the buffer after `Return`. The next renter may be reading it, and a test pool in this repository fills it with `0x5A` on return.

```csharp
pool.Return(rented, clearArray: false);
checksum = Checksum(rented.AsSpan(0, length));
```

3. Returning the same buffer twice. `ArrayPool<byte>.Shared` does not reliably throw. A second `Return` can corrupt the pool or alias two callers.

4. Returning an array you did not rent, including a `new byte[]` you allocated yourself or a buffer another component still owns.

5. Returning the rented array to your caller and also returning it to the pool. The caller and the next renter then share memory.

6. Reading `rented.Length` instead of the requested length. The array can be longer than the document and can contain bytes from an earlier renter.

```csharp
TransformInPlace(rented); // wrong: includes capacity past input.Length
```

7. Assuming every rented array is zeroed. A newly allocated array is zeroed. A reused array is not, unless the previous `Return` used `clearArray: true`.

8. Awaiting work that keeps using the array, then returning it in `finally` before that work finishes.

```csharp
byte[] rented = pool.Rent(length);
try
{
    var task = WriteLaterAsync(rented);
    return task;
}
finally
{
    pool.Return(rented, clearArray: false);
}
```

Hold the buffer across the `await` inside one `try` / `finally`, and do not let another worker use it after `Return`. The processors in this project are synchronous so they do not cross that boundary.

## What the tests check

- The owned result is a different array and stays valid after the test pool poisons the rented one.
- An oversized rental leaves the tail bytes unchanged.
- A transform exception and a cancellation thrown after `Rent` each return the buffer once.
- A payload that fails the size limit never calls `Rent`.
- Concurrent calls return as many buffers as they rent.
- The tracking pool itself rejects a second `Return` and a foreign array. Production tests do not read private fields of `ArrayPool<byte>.Shared`.
