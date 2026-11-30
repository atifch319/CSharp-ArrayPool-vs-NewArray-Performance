# Security and clearing

Document bytes are treated as sensitive. The HTTP API returns a checksum, lengths, and the processing mode. It does not return the payload, and the controller logs those same non-payload fields. Rejected requests log a reason code and lengths, not the Base64 text.

`DocumentProcessing:MaxPayloadBytes` defaults to 1 MiB and cannot be configured above 8 MiB. Kestrel's request-body limit is set from that value so a huge JSON body is refused before the processor runs.

## The clearing policy

`DocumentProcessing:ClearWorkingBuffers` defaults to `false`.

When it is `true`:

- `ArrayPoolDocumentProcessor` calls `Return(rented, clearArray: true)`.
- `NewArrayDocumentProcessor` calls `Array.Clear` on the temporary array after the owned result has been copied.

`clearArray: true` overwrites the entire rented array, including capacity past the logical length. The cost scales with the rented length, which can be larger than the document. The benchmarks `ClearCost_4KB` and `ClearCost_128KB` measure that cost for this operation.

## What clearing does not do

Clearing the working buffer leaves these copies intact:

- the caller-owned canonical result
- the input buffer supplied by the caller or by Base64 decoding
- any log, trace, or crash dump that already captured the bytes
- CPU caches, page-file contents, and unmanaged copies this sample does not control

A cleared pool buffer can still be reused later. Clearing reduces the chance that the next renter reads leftover document bytes. It is not a general secret-erasure guarantee, and it does not replace transport security, access control, or a decision about whether the owned result should also be wiped after the caller is done with it.

Turning the flag on for every call makes a hot path write the full buffer twice: once to transform it and once to erase it. Leave it off when the working data is not sensitive. Turn it on when leftover bytes in a reused buffer are part of the threat model, and include that setting in the benchmark you use to make the decision.
