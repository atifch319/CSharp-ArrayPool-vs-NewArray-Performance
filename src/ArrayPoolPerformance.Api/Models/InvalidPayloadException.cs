namespace ArrayPoolPerformance.Api.Models;

public sealed class InvalidPayloadException : Exception
{
    public InvalidPayloadException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
