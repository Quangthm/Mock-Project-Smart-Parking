namespace SmartParking.IoTService.Tests;

internal sealed class KnowledgeChatProviderTransport(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler, IHttpClientFactory
{
    public string? ClientName { get; private set; }

    public HttpClient CreateClient(string name)
    {
        ClientName = name;
        return new HttpClient(this, disposeHandler: false);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        send(request, cancellationToken);
}
