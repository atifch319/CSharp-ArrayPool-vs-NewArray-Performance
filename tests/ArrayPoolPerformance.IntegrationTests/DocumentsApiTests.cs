using System.Net;
using System.Net.Http.Json;
using System.Text;
using ArrayPoolPerformance.Api.Configuration;
using ArrayPoolPerformance.Api.Controllers;
using ArrayPoolPerformance.Api.Dtos;
using ArrayPoolPerformance.Api.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ArrayPoolPerformance.IntegrationTests;

public sealed class DocumentsApiTests : IClassFixture<DocumentsApiFactory>
{
    private readonly DocumentsApiFactory _factory;

    public DocumentsApiTests(DocumentsApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData(DocumentsController.NewArrayRoute, "new-array")]
    [InlineData(DocumentsController.ArrayPoolRoute, "array-pool")]
    public async Task KnownVector_ReturnsChecksumWithoutPayloadBytes(string route, string mode)
    {
        using HttpClient client = _factory.CreateClient();
        HttpResponseMessage response = await client.PostAsJsonAsync(route, new { contentBase64 = "AQIDBA==" });
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        DocumentProcessResponse? payload = await response.Content.ReadFromJsonAsync<DocumentProcessResponse>();
        Assert.NotNull(payload);
        Assert.Equal("73477A25", payload.Checksum);
        Assert.Equal(4, payload.InputLength);
        Assert.Equal(4, payload.ResultLength);
        Assert.Equal(mode, payload.ProcessingMode);
        Assert.DoesNotContain("AQIDBA", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BothEndpoints_ReturnTheSameBusinessResult()
    {
        byte[] input = DeterministicPayload.Create(96);
        string encoded = Convert.ToBase64String(input);
        using HttpClient client = _factory.CreateClient();

        DocumentProcessResponse left = await PostAsync(client, DocumentsController.NewArrayRoute, encoded);
        DocumentProcessResponse right = await PostAsync(client, DocumentsController.ArrayPoolRoute, encoded);

        Assert.Equal(left.Checksum, right.Checksum);
        Assert.Equal(96, left.InputLength);
        Assert.Equal(96, right.ResultLength);
        Assert.Equal("new-array", left.ProcessingMode);
        Assert.Equal("array-pool", right.ProcessingMode);
    }

    [Theory]
    [InlineData(DocumentsController.NewArrayRoute)]
    [InlineData(DocumentsController.ArrayPoolRoute)]
    public async Task EmptyDocument_IsAccepted(string route)
    {
        using HttpClient client = _factory.CreateClient();
        HttpResponseMessage response = await client.PostAsJsonAsync(route, new { contentBase64 = "" });
        DocumentProcessResponse? payload = await response.Content.ReadFromJsonAsync<DocumentProcessResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(payload);
        Assert.Equal("811C9DC5", payload.Checksum);
        Assert.Equal(0, payload.InputLength);
        Assert.Equal(0, payload.ResultLength);
    }

    [Theory]
    [InlineData(DocumentsController.NewArrayRoute)]
    [InlineData(DocumentsController.ArrayPoolRoute)]
    public async Task MissingContent_IsBadRequest(string route)
    {
        using HttpClient client = _factory.CreateClient();
        HttpResponseMessage response = await client.PostAsJsonAsync(route, new { });
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("required", body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(DocumentsController.NewArrayRoute)]
    [InlineData(DocumentsController.ArrayPoolRoute)]
    public async Task InvalidBase64_IsBadRequestAndIsNotEchoed(string route)
    {
        const string invalid = "****not-base64****";
        using HttpClient client = _factory.CreateClient();
        HttpResponseMessage response = await client.PostAsJsonAsync(route, new { contentBase64 = invalid });
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(invalid, body, StringComparison.Ordinal);
        Assert.DoesNotContain(invalid, string.Join('\n', _factory.LoggerProvider.Messages), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(DocumentsController.NewArrayRoute)]
    [InlineData(DocumentsController.ArrayPoolRoute)]
    public async Task PayloadAtTheLimit_IsAccepted_AndOneByteOver_IsRejected(string route)
    {
        using HttpClient client = _factory.CreateClient();
        string accepted = Convert.ToBase64String(DeterministicPayload.Create(_factory.MaxPayloadBytes));
        string rejected = Convert.ToBase64String(DeterministicPayload.Create(_factory.MaxPayloadBytes + 1));

        HttpResponseMessage ok = await client.PostAsJsonAsync(route, new { contentBase64 = accepted });
        HttpResponseMessage tooLarge = await client.PostAsJsonAsync(route, new { contentBase64 = rejected });

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        string body = await tooLarge.Content.ReadAsStringAsync();
        Assert.DoesNotContain(rejected, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logs_RecordLengthsAndChecksum_AndOmitPayloadBytes()
    {
        byte[] input = [0x10, 0x20, 0x30, 0x40, 0x50, 0x61, 0x72, 0x73];
        string encoded = Convert.ToBase64String(input);
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(DocumentsController.ArrayPoolRoute, new { contentBase64 = encoded });
        DocumentProcessResponse? payload = await response.Content.ReadFromJsonAsync<DocumentProcessResponse>();
        string logs = string.Join('\n', _factory.LoggerProvider.Messages);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(payload);
        Assert.Contains("Document processed", logs, StringComparison.Ordinal);
        Assert.Contains("array-pool", logs, StringComparison.Ordinal);
        Assert.Contains(payload.Checksum, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(encoded, logs, StringComparison.Ordinal);
    }

    [Fact]
    public void ServiceRegistration_ResolvesBothProcessorsAndOptions()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        NewArrayDocumentProcessor fresh = scope.ServiceProvider.GetRequiredService<NewArrayDocumentProcessor>();
        ArrayPoolDocumentProcessor pooled = scope.ServiceProvider.GetRequiredService<ArrayPoolDocumentProcessor>();
        DocumentProcessingOptions options = scope.ServiceProvider.GetRequiredService<IOptions<DocumentProcessingOptions>>().Value;

        Assert.NotNull(fresh);
        Assert.NotNull(pooled);
        Assert.Equal(256, options.MaxPayloadBytes);
        Assert.False(options.ClearWorkingBuffers);
    }

    [Fact]
    public void InvalidConfiguration_PreventsStartup()
    {
        using var factory = new DocumentsApiFactory { MaxPayloadBytes = 0 };

        Exception? ex = Record.Exception(() => factory.CreateClient());

        Assert.NotNull(ex);
        Assert.Contains("MaxPayloadBytes", ex.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MalformedJson_IsRejected()
    {
        using HttpClient client = _factory.CreateClient();
        using var content = new StringContent("{", Encoding.UTF8, "application/json");
        HttpResponseMessage response = await client.PostAsync(DocumentsController.NewArrayRoute, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<DocumentProcessResponse> PostAsync(HttpClient client, string route, string encoded)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(route, new { contentBase64 = encoded });
        response.EnsureSuccessStatusCode();
        DocumentProcessResponse? payload = await response.Content.ReadFromJsonAsync<DocumentProcessResponse>();
        return payload ?? throw new InvalidOperationException("The API returned an empty body.");
    }
}
