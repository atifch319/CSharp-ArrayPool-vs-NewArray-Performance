namespace ArrayPoolPerformance.Api.Services;

/// <summary>
/// Shared document operation used by both processors.
/// Each byte is mixed with its index and rotated left by one. The checksum is FNV-1a 32-bit.
/// </summary>
public static class DocumentCanonicalizer
{
    public const uint FnvOffsetBasis = 2166136261;

    public const uint FnvPrime = 16777619;

    public static void TransformInPlace(Span<byte> buffer)
    {
        for (int i = 0; i < buffer.Length; i++)
        {
            byte mixed = (byte)(buffer[i] + (byte)(i * 31 + 17));
            buffer[i] = (byte)((mixed << 1) | (mixed >> 7));
        }
    }

    public static uint ComputeChecksum(ReadOnlySpan<byte> data)
    {
        uint hash = FnvOffsetBasis;
        for (int i = 0; i < data.Length; i++)
        {
            hash ^= data[i];
            hash *= FnvPrime;
        }

        return hash;
    }

    /// <summary>
    /// Allocates the caller-owned result. This copy is required in both processors
    /// so the caller never holds a pooled array.
    /// </summary>
    public static byte[] CreateResult(ReadOnlySpan<byte> transformed)
    {
        byte[] owned = new byte[transformed.Length];
        transformed.CopyTo(owned);
        return owned;
    }
}
