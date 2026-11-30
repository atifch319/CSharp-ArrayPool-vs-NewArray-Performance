using System.Globalization;
using ArrayPoolPerformance.Api.Models;

namespace ArrayPoolPerformance.Api.Dtos;

public static class DocumentResponses
{
    public static DocumentProcessResponse FromResult(DocumentProcessResult result)
    {
        return new DocumentProcessResponse
        {
            Checksum = result.Checksum.ToString("X8", CultureInfo.InvariantCulture),
            InputLength = result.InputLength,
            ResultLength = result.ResultLength,
            ProcessingMode = ToModeName(result.Mode)
        };
    }

    public static string ToModeName(ProcessingMode mode)
    {
        return mode switch
        {
            ProcessingMode.NewArray => "new-array",
            ProcessingMode.ArrayPool => "array-pool",
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown processing mode.")
        };
    }
}
