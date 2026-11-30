using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Dtos;
using ArrayPoolPerformance.Api.Models;
using ArrayPoolPerformance.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ArrayPoolPerformance.Api.Controllers;

[ApiController]
[Route("api/documents")]
[Produces("application/json")]
public sealed class DocumentsController : ControllerBase
{
    public const string NewArrayRoute = "/api/documents/process/new-array";

    public const string ArrayPoolRoute = "/api/documents/process/array-pool";

    private readonly NewArrayDocumentProcessor _newArray;
    private readonly ArrayPoolDocumentProcessor _arrayPool;
    private readonly DocumentProcessingOptions _options;
    private readonly ILogger<DocumentsController> _logger;

    public DocumentsController(
        NewArrayDocumentProcessor newArray,
        ArrayPoolDocumentProcessor arrayPool,
        IOptions<DocumentProcessingOptions> options,
        ILogger<DocumentsController> logger)
    {
        _newArray = newArray;
        _arrayPool = arrayPool;
        _options = options.Value;
        _logger = logger;
    }

    [HttpPost("process/new-array")]
    [ProducesResponseType(typeof(DocumentProcessResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status413PayloadTooLarge)]
    public ActionResult<DocumentProcessResponse> ProcessWithNewArray(
        [FromBody] DocumentProcessRequest? request,
        CancellationToken cancellationToken)
    {
        return Execute(request, useArrayPool: false, cancellationToken);
    }

    [HttpPost("process/array-pool")]
    [ProducesResponseType(typeof(DocumentProcessResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status413PayloadTooLarge)]
    public ActionResult<DocumentProcessResponse> ProcessWithArrayPool(
        [FromBody] DocumentProcessRequest? request,
        CancellationToken cancellationToken)
    {
        return Execute(request, useArrayPool: true, cancellationToken);
    }

    private ActionResult<DocumentProcessResponse> Execute(
        DocumentProcessRequest? request,
        bool useArrayPool,
        CancellationToken cancellationToken)
    {
        if (request is null || request.ContentBase64 is null)
        {
            _logger.LogWarning(
                "Document rejected. Status={Status} Reason={Reason}",
                StatusCodes.Status400BadRequest,
                "missing-content");
            return BadRequest(ErrorResponse.Create(
                StatusCodes.Status400BadRequest,
                "Invalid document payload",
                "A Base64 document payload is required."));
        }

        byte[] payload;
        try
        {
            payload = Decode(request.ContentBase64, _options.MaxPayloadBytes);
        }
        catch (PayloadTooLargeException ex)
        {
            _logger.LogWarning(
                "Document rejected. Status={Status} Reason={Reason} MaxPayloadBytes={MaxPayloadBytes} ActualLength={ActualLength}",
                StatusCodes.Status413PayloadTooLarge,
                "payload-too-large",
                ex.MaxPayloadBytes,
                ex.ActualLength);
            return StatusCode(
                StatusCodes.Status413PayloadTooLarge,
                ErrorResponse.Create(
                    StatusCodes.Status413PayloadTooLarge,
                    "Payload too large",
                    $"The document exceeds the maximum payload of {_options.MaxPayloadBytes} bytes."));
        }
        catch (InvalidPayloadException)
        {
            _logger.LogWarning(
                "Document rejected. Status={Status} Reason={Reason}",
                StatusCodes.Status400BadRequest,
                "invalid-base64");
            return BadRequest(ErrorResponse.Create(
                StatusCodes.Status400BadRequest,
                "Invalid document payload",
                "ContentBase64 must be a valid Base64 string."));
        }

        DocumentProcessResult result = useArrayPool
            ? _arrayPool.Process(payload, cancellationToken)
            : _newArray.Process(payload, cancellationToken);

        DocumentProcessResponse response = DocumentResponses.FromResult(result);
        _logger.LogInformation(
            "Document processed. Mode={ProcessingMode} InputLength={InputLength} ResultLength={ResultLength} Checksum={Checksum}",
            response.ProcessingMode,
            response.InputLength,
            response.ResultLength,
            response.Checksum);
        return Ok(response);
    }

    private static byte[] Decode(string contentBase64, int maxPayloadBytes)
    {
        if (contentBase64.Length == 0)
        {
            return Array.Empty<byte>();
        }

        int maxEncodedChars = checked((maxPayloadBytes / 3 + 1) * 4);
        if (contentBase64.Length > maxEncodedChars)
        {
            int estimatedBytes = contentBase64.Length / 4 * 3;
            throw new PayloadTooLargeException(Math.Max(estimatedBytes, maxPayloadBytes + 1), maxPayloadBytes);
        }

        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(contentBase64);
        }
        catch (FormatException ex)
        {
            throw new InvalidPayloadException("ContentBase64 must be a valid Base64 string.", ex);
        }

        if (decoded.Length > maxPayloadBytes)
        {
            throw new PayloadTooLargeException(decoded.Length, maxPayloadBytes);
        }

        return decoded;
    }
}
