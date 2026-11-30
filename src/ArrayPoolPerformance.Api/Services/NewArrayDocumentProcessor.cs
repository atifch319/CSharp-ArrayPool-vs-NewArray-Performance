using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Models;
using Microsoft.Extensions.Options;

namespace ArrayPoolPerformance.Api.Services;

/// <summary>
/// Allocates a new temporary <see cref="byte"/> array for every call.
/// The array is exact-sized and zero-initialized by the runtime. The GC reclaims it.
/// The returned payload is a second, caller-owned array.
/// </summary>
public sealed class NewArrayDocumentProcessor
{
    private readonly DocumentProcessingOptions _options;

    public NewArrayDocumentProcessor(IOptions<DocumentProcessingOptions> options)
        : this(options.Value)
    {
    }

    public NewArrayDocumentProcessor(DocumentProcessingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        DocumentProcessingOptionsValidator.EnsureValid(options);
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

        byte[] buffer = new byte[input.Length];
        try
        {
            return DocumentWork.Complete(
                input,
                buffer,
                ProcessingMode.NewArray,
                cancellationToken,
                transformOverride);
        }
        finally
        {
            if (_options.ClearWorkingBuffers)
            {
                Array.Clear(buffer);
            }
        }
    }
}
