namespace ArrayPoolPerformance.Api.Models;

public sealed class PayloadTooLargeException : Exception
{
    public PayloadTooLargeException(int actualLength, int maxPayloadBytes)
        : base($"The document payload is {actualLength} bytes, which exceeds the limit of {maxPayloadBytes} bytes.")
    {
        ActualLength = actualLength;
        MaxPayloadBytes = maxPayloadBytes;
    }

    public int ActualLength { get; }

    public int MaxPayloadBytes { get; }
}
