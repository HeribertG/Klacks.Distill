// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using System.Text;
using Klacks.Distill.Api.Infrastructure.Llm;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class LlmHttpClientTests
{
    private const string AuthorizationHeader = "Authorization";
    private const string KeyMarker = "Bearer llm-key-marker";
    private const int ReadBufferSize = 4096;
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    [Test]
    public async Task A_redirect_is_not_followed_so_key_headers_and_mail_text_stay_with_the_configured_host()
    {
        using var target = StartListener();
        using var origin = StartListener();
        _ = ServeOnceAsync(target, "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        var originRequest = ServeOnceAsync(
            origin,
            $"HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:{Port(target)}/elsewhere\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        using var provider = new ServiceCollection().AddLlmHttpClient().BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(LlmProviderFactory.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{Port(origin)}/v1/chat") { Content = new StringContent("mail text") };
        request.Headers.TryAddWithoutValidation(AuthorizationHeader, KeyMarker);
        using var timeout = new CancellationTokenSource(TestTimeout);

        using var response = await client.SendAsync(request, timeout.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        (await originRequest).ShouldContain(KeyMarker);
        target.Pending().ShouldBeFalse();
    }

    private static TcpListener StartListener()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return listener;
    }

    private static int Port(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    private static async Task<string> ServeOnceAsync(TcpListener listener, string response)
    {
        try
        {
            using var accepted = await listener.AcceptTcpClientAsync();
            var stream = accepted.GetStream();
            var buffer = new byte[ReadBufferSize];
            var read = await stream.ReadAsync(buffer);
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response));
            return Encoding.ASCII.GetString(buffer, 0, read);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or SocketException or InvalidOperationException)
        {
            return string.Empty;
        }
    }
}
