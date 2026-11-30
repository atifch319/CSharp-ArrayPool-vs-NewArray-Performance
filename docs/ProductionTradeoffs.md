# Production tradeoffs

Reuse buffers when measurement justifies the complexity.

## `new byte[]`

The runtime allocates an exact array and zero-initializes it. Ownership stays with the GC. There is no `Return`, no double-return hazard, and no leftover bytes from a previous caller.

That is the better default when:

- the array is the object you return to the caller
- the operation is infrequent
- the buffer is small enough that gen0 can absorb it
- the surrounding code is hard to put inside one `try` / `finally`
- a profile has not shown allocation pressure

Every call creates an array. Whether that matters depends on the allocation rate, the size, the lifetime, and the rest of the request.

## `ArrayPool<byte>`

`Rent` can hand back an array that was returned earlier. On a hot path that needs scratch space, that can remove a source of gen0 or large-object allocations and lower GC CPU. The pool can also keep those arrays alive, so the working set stays higher after a spike.

The costs are real:

- every path, including exceptions and cancellation, has to return the buffer once
- the array may be larger than the request
- a reused array may contain previous data
- `clearArray: true` writes the whole rented length and still does not erase other copies
- `Rent` itself allocates whenever the pool cannot satisfy it
- some small workloads spend more time in rent and return than they save

## How to choose

Profile the real request, then benchmark the isolated operation with the same payload sizes and the same clearing policy you intend to ship.

Prefer `new byte[]` when the measurement is flat or when the code becomes brittle. Prefer the pool when the profile shows temporary-buffer allocation, you can keep ownership local, and the retained memory is acceptable.

Do not replace every `new byte[]` with `ArrayPool`. In this sample the owned canonical result stays a normal array on both paths, because the caller has to keep it after the working buffer is released.
