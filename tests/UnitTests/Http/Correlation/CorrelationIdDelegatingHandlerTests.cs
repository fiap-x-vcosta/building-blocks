using BuildingBlocks.Http.Correlation;
using BuildingBlocks.Http.Middleware;

namespace UnitTests.Http.Correlation;

public class CorrelationIdDelegatingHandlerTests
{
    [Fact]
    public async Task SendAsync_AddsHeader_FromCorrelationContext()
    {
        var inner = new CaptureHeadersHandler();
        var handler = new CorrelationIdDelegatingHandler { InnerHandler = inner };
        using var client = new HttpClient(handler);

        using (CorrelationContext.Begin("corr-http-1"))
        {
            await client.GetAsync("http://localhost/health");
        }

        Assert.True(inner.Headers.TryGetValues(RequestIdMiddleware.HeaderName, out var values));
        Assert.Equal("corr-http-1", Assert.Single(values));
    }

    [Fact]
    public async Task SendAsync_DoesNotOverrideExistingHeader()
    {
        var inner = new CaptureHeadersHandler();
        var handler = new CorrelationIdDelegatingHandler { InnerHandler = inner };
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://localhost/health");
        request.Headers.TryAddWithoutValidation(RequestIdMiddleware.HeaderName, "already-set");

        using (CorrelationContext.Begin("corr-http-2"))
        {
            await client.SendAsync(request);
        }

        Assert.True(inner.Headers.TryGetValues(RequestIdMiddleware.HeaderName, out var values));
        Assert.Equal("already-set", Assert.Single(values));
    }

    private sealed class CaptureHeadersHandler : HttpMessageHandler
    {
        public System.Net.Http.Headers.HttpRequestHeaders Headers { get; private set; } = null!;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Headers = request.Headers;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
        }
    }
}
