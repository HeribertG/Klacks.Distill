// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Speech;
using Klacks.Distill.Tests.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The real client of the local speech service on the wire (a listener on this machine, nothing else): the request carries no Origin
/// (nor cookie nor referer) and the bearer key as the service expects, a redirect is not followed (the key and the audio stay with
/// the configured host), a speech service on this machine is reachable (no private-network block), and the client has no log lines of
/// its own and no timeout of its own.
/// </summary>
[TestFixture]
public class LocalSttHttpClientTests
{
    private const string ApiKey = "wire-key-marker-41ce";
    private const string OkAnswer = "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 15\r\nConnection: close\r\n\r\n{\"text\":\"wire\"}";
    private const int ReadBufferSize = 4096;
    private const string HeaderEnd = "\r\n\r\n";
    private const string ContentLengthHeader = "Content-Length:";

    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

    [Test]
    public async Task The_request_on_the_wire_has_a_bearer_key_a_multipart_body_and_no_browser_header()
    {
        using var listener = StartListener();
        var served = ServeOnceAsync(listener, OkAnswer);
        using var services = new ServiceCollection().AddLocalSttHttpClient().BuildServiceProvider();
        var client = new LocalSttClient(services.GetRequiredService<IHttpClientFactory>(), NullLogger<LocalSttClient>.Instance, TimeProvider.System);

        var result = await client.TranscribeAsync(UrlOf(listener), ApiKey, TestWav.Pcm16Mono(), "de", CancellationToken.None)
            .WaitAsync(TestTimeout);

        result.Text.ShouldBe("wire");
        var head = (await served.WaitAsync(TestTimeout)).Split(HeaderEnd)[0];
        var lines = head.Split("\r\n");
        lines[0].ShouldBe("POST /v1/audio/transcriptions HTTP/1.1");
        lines.ShouldContain($"Authorization: Bearer {ApiKey}");
        lines.ShouldContain(line => line.StartsWith("Content-Type: multipart/form-data; boundary=", StringComparison.Ordinal));
        foreach (var forbidden in new[] { "Origin:", "Cookie:", "Referer:" })
        {
            lines.ShouldNotContain(line => line.StartsWith(forbidden, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Test]
    public async Task A_redirect_is_not_followed_so_the_key_and_the_audio_stay_with_the_configured_host()
    {
        using var target = StartListener();
        using var origin = StartListener();
        _ = ServeOnceAsync(target, OkAnswer);
        var originRequest = ServeOnceAsync(
            origin,
            $"HTTP/1.1 307 Temporary Redirect\r\nLocation: {UrlOf(target)}v1/audio/transcriptions\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        using var services = new ServiceCollection().AddLocalSttHttpClient().BuildServiceProvider();
        var client = new LocalSttClient(services.GetRequiredService<IHttpClientFactory>(), NullLogger<LocalSttClient>.Instance, TimeProvider.System);

        var result = await client.TranscribeAsync(UrlOf(origin), ApiKey, TestWav.Pcm16Mono(), "de", CancellationToken.None)
            .WaitAsync(TestTimeout);

        result.Failure.ShouldBe(SpeechFailureKind.Refused);
        (await originRequest.WaitAsync(TestTimeout)).ShouldContain(ApiKey);
        target.Pending().ShouldBeFalse();
    }

    [Test]
    public async Task The_health_check_reaches_a_service_on_this_machine_and_sends_no_key()
    {
        using var listener = StartListener();
        var served = ServeOnceAsync(listener, "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{}");
        using var services = new ServiceCollection().AddLocalSttHttpClient().BuildServiceProvider();
        var client = new LocalSttClient(services.GetRequiredService<IHttpClientFactory>(), NullLogger<LocalSttClient>.Instance, TimeProvider.System);

        var result = await client.CheckHealthAsync(UrlOf(listener), CancellationToken.None).WaitAsync(TestTimeout);

        result.ShouldBeNull();
        var request = await served.WaitAsync(TestTimeout);
        request.ShouldStartWith("GET /health HTTP/1.1");
        request.ShouldNotContain("Authorization", Case.Insensitive);
        request.ShouldNotContain("Origin:", Case.Insensitive);
    }

    [Test]
    public async Task A_closed_port_is_unreachable()
    {
        int port;
        using (var closed = StartListener())
        {
            port = Port(closed);
        }

        using var services = new ServiceCollection().AddLocalSttHttpClient().BuildServiceProvider();
        var client = new LocalSttClient(services.GetRequiredService<IHttpClientFactory>(), NullLogger<LocalSttClient>.Instance, TimeProvider.System);

        (await client.CheckHealthAsync($"http://127.0.0.1:{port}/", CancellationToken.None).WaitAsync(TestTimeout))
            .ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public void The_registered_client_follows_no_redirect_and_has_no_timeout_or_log_handler_of_its_own()
    {
        using var services = new ServiceCollection().AddLocalSttHttpClient().BuildServiceProvider();

        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(LocalSttContract.HttpClientName);
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(LocalSttContract.HttpClientName);

        var chain = new List<HttpMessageHandler>();
        for (var current = handler; current is not null; current = (current as DelegatingHandler)?.InnerHandler)
        {
            chain.Add(current);
        }

        chain.OfType<SocketsHttpHandler>().Single().AllowAutoRedirect.ShouldBeFalse();
        chain.Select(item => item.GetType().Name).ShouldNotContain(name => name.Contains("Logging", StringComparison.Ordinal));
        client.Timeout.ShouldBe(Timeout.InfiniteTimeSpan);
    }

    private static TcpListener StartListener()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return listener;
    }

    private static int Port(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    private static string UrlOf(TcpListener listener) => $"http://127.0.0.1:{Port(listener)}/";

    private static async Task<string> ServeOnceAsync(TcpListener listener, string response)
    {
        try
        {
            using var accepted = await listener.AcceptTcpClientAsync();
            var stream = accepted.GetStream();
            var received = new StringBuilder();
            var buffer = new byte[ReadBufferSize];
            var expectedTotal = int.MaxValue;
            var total = 0;
            while (total < expectedTotal)
            {
                var read = await stream.ReadAsync(buffer);
                if (read == 0)
                {
                    break;
                }

                received.Append(Encoding.Latin1.GetString(buffer, 0, read));
                total += read;
                var text = received.ToString();
                var headEnd = text.IndexOf(HeaderEnd, StringComparison.Ordinal);
                if (headEnd >= 0 && expectedTotal == int.MaxValue)
                {
                    expectedTotal = headEnd + HeaderEnd.Length + ContentLengthOf(text[..headEnd]);
                }
            }

            await stream.WriteAsync(Encoding.ASCII.GetBytes(response));
            return received.ToString();
        }
        catch (Exception exception) when (exception is ObjectDisposedException or SocketException or InvalidOperationException or IOException)
        {
            return string.Empty;
        }
    }

    private static int ContentLengthOf(string head)
    {
        var line = head.Split("\r\n").FirstOrDefault(item => item.StartsWith(ContentLengthHeader, StringComparison.OrdinalIgnoreCase));
        return line is null ? 0 : int.Parse(line[ContentLengthHeader.Length..].Trim());
    }
}
