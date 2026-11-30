using System.Buffers;
using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Models;
using Microsoft.Extensions.Options;

namespace ArrayPoolPerformance.Api.Services;

/// <summary>
/// Rents a temporary buffer from an <see cref="ArrayPool{T}"/>.
/// Rent can return a larger array, and a reused array can contain older bytes.
/// Only <c>input.Length</c> bytes are treated as initialized. The rented array is
/// returned in <c>finally</c> and is never the object handed back to the caller.
/// </summary>
public sealed class ArrayPoolDocumentProcessor
{
    private readonly ArrayPool<byte> _pool;
    private readonly DocumentProcessingOptions _options;

    public ArrayPoolDocumentProcessor(IOptions<DocumentProcessingOptions> options)
        : this(ArrayPool<byte>.Shared, options)
    {
    }

    public ArrayPoolDocumentProcessor(ArrayPool<byte> pool, IOptions<DocumentProcessingOptions> options)
        : this(pool, options.Value)
    {
    }

    public ArrayPoolDocumentProcessor(ArrayPool<byte> pool, DocumentProcessingOptions options)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(options);
        DocumentProcessingOptionsValidator.EnsureValid(options);
        _pool = pool;
        _options = options;
    }

    public DocumentProcessResult Process(ReadOnlySpan<byte> input, CancellationToken cancellationToken = default)
    {
        return Process(input, transformOverride: null, cancellationToken);
    }

    internal DocumentProcessResult Process(
        ReadOnlySpan<byte> input,
        Action<Span<byte>>? transformOverride,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PayloadGuard.EnsureWithinLimit(input.Length, _options.MaxPayloadBytes);

        byte[] rented = _pool.Rent(input.Length);
        try
        {
            Span<byte> working = rented.AsSpan(0, input.Length);
            return DocumentWork.Complete(
                input,
                working,
                ProcessingMode.ArrayPool,
                cancellationToken,
                transformOverride);
        }
        finally
        {
            _pool.Return(rented, clearArray: _options.ClearWorkingBuffers);
        }
    }
}
