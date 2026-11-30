namespace ArrayPoolPerformance.Api.Services;

/// <summary>
/// Repeatable payloads shared by tests and benchmarks. Not used by the HTTP API.
/// </summary>
internal static class DeterministicPayload
{
    public static byte[] Create(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        byte[] data = new byte[length];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = (byte)(i * 17 + 3);
        }

        return data;
    }
}
