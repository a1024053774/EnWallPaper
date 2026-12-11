using System.Net;
using EnWallPaper.Core;

namespace EnWallPaper.Core.Tests;

public class HttpTests
{
    private sealed class StubHandler(Func<int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(respond(Calls));
        }
    }

    [Fact]
    public async Task Persistent429StopsAfterBoundedRetries()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage((HttpStatusCode)429) { Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMilliseconds(1)) } });
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.invalid/");
        var ex = await Assert.ThrowsAsync<HttpRateLimitedException>(() => Http.SendAsync(client, request));
        Assert.Contains("429", ex.Message);
        Assert.Equal(1, ex.RetryAfterSeconds);
        Assert.Equal(6, handler.Calls);
    }

    [Fact]
    public async Task PastRetryAfterDateIsTreatedAsZero()
    {
        var handler = new StubHandler(call => call == 1
            ? new HttpResponseMessage((HttpStatusCode)429) { Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(DateTimeOffset.UtcNow.AddMinutes(-2)) } }
            : new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.invalid/");
        using var response = await Http.SendAsync(client, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task One429ThenSuccessReturnsResponse()
    {
        var handler = new StubHandler(call => call == 1
            ? new HttpResponseMessage((HttpStatusCode)429) { Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero) } }
            : new HttpResponseMessage(HttpStatusCode.Accepted));
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.invalid/");
        using var response = await Http.SendAsync(client, request);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(2, handler.Calls);
    }
}
