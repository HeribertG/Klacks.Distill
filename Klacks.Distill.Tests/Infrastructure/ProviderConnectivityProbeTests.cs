// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ProviderConnectivityProbeTests
{
    private const string BaseUrl = "https://api.groq.com/openai/v1/";

    [TestCase(HttpStatusCode.OK, ProviderConnectivity.Reachable)]
    [TestCase(HttpStatusCode.Unauthorized, ProviderConnectivity.ReachableNeedsKey)]
    [TestCase(HttpStatusCode.Forbidden, ProviderConnectivity.ReachableNeedsKey)]
    [TestCase(HttpStatusCode.NotFound, ProviderConnectivity.Unknown)]
    [TestCase(HttpStatusCode.Found, ProviderConnectivity.Unknown)]
    [TestCase(HttpStatusCode.InternalServerError, ProviderConnectivity.Unknown)]
    public async Task The_status_of_the_models_endpoint_decides(HttpStatusCode status, ProviderConnectivity expected)
    {
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(status)));

        var result = await ProbeWith(handler).ProbeAsync(BaseUrl, CancellationToken.None);

        result.ShouldBe(expected);
        var request = handler.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Get);
        request.RequestUri.ShouldBe(new Uri(BaseUrl + "models"));
        request.Headers.Authorization.ShouldBeNull();
        request.Headers.Select(header => header.Key).ShouldNotContain("x-api-key");
        request.Headers.Select(header => header.Key).ShouldNotContain("x-goog-api-key");
    }

    [Test]
    public async Task A_network_failure_or_a_blocked_address_is_unreachable()
    {
        var failing = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("refused"));
        var blocked = new FuncHttpMessageHandler((_, _) =>
            throw new HttpRequestException("blocked", new PrivateNetworkAccessBlockedException("api.groq.com")));

        (await ProbeWith(failing).ProbeAsync(BaseUrl, CancellationToken.None)).ShouldBe(ProviderConnectivity.Unreachable);
        (await ProbeWith(blocked).ProbeAsync(BaseUrl, CancellationToken.None)).ShouldBe(ProviderConnectivity.Unreachable);
    }

    [Test]
    public async Task An_endpoint_that_does_not_answer_within_five_seconds_is_unreachable()
    {
        var hanging = new FuncHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var started = DateTime.UtcNow;

        var result = await ProbeWith(hanging).ProbeAsync(BaseUrl, CancellationToken.None);

        result.ShouldBe(ProviderConnectivity.Unreachable);
        (DateTime.UtcNow - started).ShouldBeLessThan(TimeSpan.FromSeconds(10));
    }

    [Test]
    public async Task The_real_client_refuses_to_connect_to_a_private_address_so_a_listener_on_this_machine_is_never_reached()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            using var services = new ServiceCollection().AddLlmDiscoveryHttpClient().BuildServiceProvider();
            var probe = new ProviderConnectivityProbe(
                services.GetRequiredService<IHttpClientFactory>(), NullLogger<ProviderConnectivityProbe>.Instance);

            var result = await probe.ProbeAsync($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/v1/", CancellationToken.None);

            result.ShouldBe(ProviderConnectivity.Unreachable);
            listener.Pending().ShouldBeFalse();
        }
        finally
        {
            listener.Stop();
        }
    }

    [Test]
    public void The_real_client_follows_no_redirect_caps_the_answer_and_blocks_private_networks()
    {
        using var services = new ServiceCollection().AddLlmDiscoveryHttpClient().BuildServiceProvider();

        var handler = Primary(services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ProviderConnectivityProbe.HttpClientName));
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(ProviderConnectivityProbe.HttpClientName);

        handler.AllowAutoRedirect.ShouldBeFalse();
        handler.ConnectCallback.ShouldNotBeNull();
        client.MaxResponseContentBufferSize.ShouldBeLessThanOrEqualTo(64 * 1024);
        client.Timeout.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(5));
    }

    private static SocketsHttpHandler Primary(HttpMessageHandler handler)
    {
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        return (SocketsHttpHandler)handler;
    }

    private static ProviderConnectivityProbe ProbeWith(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(ProviderConnectivityProbe.HttpClientName).Returns(_ => new HttpClient(handler, disposeHandler: false));
        return new ProviderConnectivityProbe(factory, NullLogger<ProviderConnectivityProbe>.Instance);
    }
}
