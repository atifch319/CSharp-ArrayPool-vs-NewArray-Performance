namespace ArrayPoolPerformance.Api.Dtos;

/// <summary>
/// Public API shape. Payload bytes stay out of this object so logs and clients
/// do not receive document content.
/// </summary>
public sealed class DocumentProcessResponse
{
    public required string Checksum { get; init; }

    public required int InputLength { get; init; }

    public required int ResultLength { get; init; }

    public required string ProcessingMode { get; init; }
}
