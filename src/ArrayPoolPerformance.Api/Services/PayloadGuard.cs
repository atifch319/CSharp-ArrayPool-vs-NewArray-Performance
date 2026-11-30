using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Models;

namespace ArrayPoolPerformance.Api.Services;

internal static class PayloadGuard
{
    public static void EnsureWithinLimit(int length, int maxPayloadBytes)
    {
        if (length > maxPayloadBytes)
        {
            throw new PayloadTooLargeException(length, maxPayloadBytes);
        }
    }
}
