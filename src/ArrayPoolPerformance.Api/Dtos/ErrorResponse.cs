namespace ArrayPoolPerformance.Api.Dtos;

public sealed class ErrorResponse
{
    public required string Title { get; init; }

    public required int Status { get; init; }

    public required string Detail { get; init; }

    public static ErrorResponse Create(int status, string title, string detail)
    {
        return new ErrorResponse
        {
            Title = title,
            Status = status,
            Detail = detail
        };
    }
}
