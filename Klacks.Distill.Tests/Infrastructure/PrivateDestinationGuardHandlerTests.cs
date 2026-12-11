// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Application;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The check of a request that goes through the server's own proxy: the destination is checked before the request is sent, as far
/// as this server can see it, and the proxy endpoint is noted for the connect guard. A request without a proxy passes untouched
/// (the connect guard checks it), the local mode passes everything, and synchronous sending is refused.
/// </summary>
[TestFixture]
public class PrivateDestinationGuardHandlerTests
{
    private const string ProxyHost = "proxy.office.example";
    private const int ProxyPort = 3128;
    private const string BypassedHost = "direct.example.org";

    private NamedHostAddressResolver _resolver = null!;
    private ApprovedPrivateDestinations _approvals = null!;
    private OperatorProxyEndpoints _proxies = null!;
    private FuncHttpMessageHandler _inner = null!;
    private WebProxy _proxy = null!;

    [SetUp]
    public void SetUp()
    {
        _resolver = new NamedHostAddressResolver();
        _approvals = new ApprovedPrivateDestinations(new FixedLocalAddressSource());
        _proxies = new OperatorProxyEndpoints();
        _inner = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        _proxy = new WebProxy(new Uri($"http://{ProxyHost}:{ProxyPort}")) { BypassList = [BypassedHost.Replace(".", "\\.", StringComparison.Ordinal)] };
    }

    [TearDown]
    public void TearDown() => _inner.Dispose();

    [TestCase("http://10.0.0.5/v1/models")]
    [TestCase("https://10.0.0.5/v1/models")]
    [TestCase("http://127.0.0.1:11434/v1/models")]
    [TestCase("http://169.254.169.254/latest/meta-data/")]
    [TestCase("http://[::1]:11434/v1/models")]
    [TestCase("https://intranet.office.example/v1/models")]
    public async Task A_private_destination_behind_the_proxy_is_refused_before_anything_is_sent_and_the_proxy_is_not_noted(string url)
    {
        _resolver.Names["intranet.office.example"] = [IPAddress.Parse("192.168.7.7")];
        using var client = Client(_proxy);

        var failure = await Should.ThrowAsync<HttpRequestException>(async () => await client.GetAsync(url));

        failure.InnerException.ShouldBeOfType<PrivateNetworkAccessBlockedException>();
        failure.HttpRequestError.ShouldBe(HttpRequestError.ConnectionError);
        _inner.Requests.ShouldBeEmpty();
        _proxies.Contains(ProxyHost, ProxyPort).ShouldBeFalse();
    }

    [TestCase("https://api.example.org/v1/models")]
    [TestCase("https://only-the-proxy-knows.example/v1/models")]
    [TestCase("http://192.168.1.20:11434/v1/models")]
    public async Task A_public_an_unresolvable_and_an_approved_destination_go_to_the_proxy_and_the_proxy_endpoint_is_noted(string url)
    {
        _resolver.Names["api.example.org"] = [IPAddress.Parse("203.0.113.9")];
        _approvals.Replace([new ApprovedPrivateDestination { Id = Guid.NewGuid(), Network = "192.168.1.20/32", Port = 11434 }]);
        using var client = Client(_proxy);

        (await client.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.OK);

        _inner.Requests.Single().RequestUri.ShouldBe(new Uri(url));
        _proxies.Contains(ProxyHost, ProxyPort).ShouldBeTrue();
    }

    [Test]
    public async Task A_request_that_bypasses_the_proxy_or_has_no_proxy_passes_without_a_look_up()
    {
        using var bypassing = Client(_proxy);
        using var direct = Client(null);

        (await bypassing.GetAsync($"http://{BypassedHost}/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await direct.GetAsync("http://10.0.0.5/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);

        _inner.Requests.Count.ShouldBe(2);
        _resolver.Asked.ShouldBeEmpty();
        _proxies.Contains(ProxyHost, ProxyPort).ShouldBeFalse();
    }

    [Test]
    public async Task A_request_straight_to_a_noted_proxy_endpoint_is_checked_here()
    {
        _resolver.Names[ProxyHost] = [IPAddress.Parse("10.20.0.3")];
        _proxies.Note(ProxyHost, ProxyPort);
        using var direct = Client(null);

        var failure = await Should.ThrowAsync<HttpRequestException>(
            async () => await direct.GetAsync($"http://{ProxyHost}:{ProxyPort}/v1/models"));

        failure.InnerException.ShouldBeOfType<PrivateNetworkAccessBlockedException>();
        _inner.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task In_the_local_mode_the_handler_passes_everything()
    {
        using var client = new HttpClient(
            new PrivateDestinationGuardHandler(null, _proxies, _proxy) { InnerHandler = _inner }, disposeHandler: false);

        (await client.GetAsync("http://10.0.0.5/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);

        _resolver.Asked.ShouldBeEmpty();
        _proxies.Contains(ProxyHost, ProxyPort).ShouldBeFalse();
    }

    [Test]
    public void Synchronous_sending_is_refused_before_the_inner_handler_is_reached()
    {
        using var client = Client(_proxy);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.example.org/v1/models");

        Should.Throw<NotSupportedException>(() => client.Send(request));

        _inner.Requests.ShouldBeEmpty();
    }

    private HttpClient Client(IWebProxy? proxy) =>
        new(
            new PrivateDestinationGuardHandler(
                new PrivateNetworkBlockingConnectCallback(_resolver, _approvals, _proxies, NeverOpened), _proxies, proxy)
            {
                InnerHandler = _inner,
            },
            disposeHandler: false);

    private static ValueTask<Socket> NeverOpened(IPAddress address, int port, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("The handler never opens a connection itself.");
}
