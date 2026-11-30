namespace ArrayPoolPerformance.Api.Models;

/// <summary>
/// Caller-owned outcome of one document operation.
/// <see cref="TransformedPayload"/> is always a distinct array allocated for the caller.
/// </summary>
public readonly struct DocumentProcessResult
{
    public DocumentProcessResult(
        byte[] transformedPayload,
        uint checksum,
        int inputLength,
        int resultLength,
        ProcessingMode mode)
    {
        ArgumentNullException.ThrowIfNull(transformedPayload);
        TransformedPayload = transformedPayload;
        Checksum = checksum;
        InputLength = inputLength;
        ResultLength = resultLength;
        Mode = mode;
    }

    public byte[] TransformedPayload { get; }

    public uint Checksum { get; }

    public int InputLength { get; }

    public int ResultLength { get; }

    public ProcessingMode Mode { get; }
}
