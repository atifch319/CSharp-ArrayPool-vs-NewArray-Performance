using ArrayPoolPerformance.Api.Models;

namespace ArrayPoolPerformance.Api.Services;

internal static class DocumentWork
{
    public static DocumentProcessResult Complete(
        ReadOnlySpan<byte> input,
        Span<byte> working,
        ProcessingMode mode,
        CancellationToken cancellationToken,
        Action<Span<byte>>? transformOverride)
    {
        if (working.Length != input.Length)
        {
            throw new ArgumentException(
                "Working memory must be exactly the logical input length.",
                nameof(working));
        }

        cancellationToken.ThrowIfCancellationRequested();
        input.CopyTo(working);

        if (transformOverride is null)
        {
            DocumentCanonicalizer.TransformInPlace(working);
        }
        else
        {
            transformOverride(working);
        }

        cancellationToken.ThrowIfCancellationRequested();

        byte[] owned = DocumentCanonicalizer.CreateResult(working);
        uint checksum = DocumentCanonicalizer.ComputeChecksum(owned);
        return new DocumentProcessResult(owned, checksum, input.Length, owned.Length, mode);
    }
}
