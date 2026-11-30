namespace ArrayPoolPerformance.Api.Configuration;

/// <summary>
/// Limits and the sensitive-data policy for document processing.
/// Clearing is optional because it has a real CPU cost and still does not
/// erase every copy of the data.
/// </summary>
public sealed class DocumentProcessingOptions
{
    public const string SectionName = "DocumentProcessing";

    /// <summary>Default request limit: 1 MiB of decoded payload bytes.</summary>
    public const int DefaultMaxPayloadBytes = 1_048_576;

    /// <summary>Hard ceiling so a misconfigured host cannot accept unbounded buffers.</summary>
    public const int AbsoluteMaxPayloadBytes = 8 * 1024 * 1024;

    public int MaxPayloadBytes { get; set; } = DefaultMaxPayloadBytes;

    /// <summary>
    /// When true, working memory is overwritten before it is released.
    /// For <see cref="System.Buffers.ArrayPool{T}"/> that means <c>Return(clearArray: true)</c>,
    /// which clears the entire rented array, including unused capacity.
    /// For <c>new byte[]</c> the temporary array is cleared before it becomes garbage.
    /// The owned result and the caller's input are separate copies and are not cleared.
    /// </summary>
    public bool ClearWorkingBuffers { get; set; }
}
