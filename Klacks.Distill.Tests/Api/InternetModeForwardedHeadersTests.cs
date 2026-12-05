// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Presentation.Hosting;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The forwarded headers of the internet mode. On real Kestrel the caller is 127.0.0.1, which is never in a (private) proxy network:
/// <c>X-Forwarded-Proto: https</c> is not believed, so no HSTS is sent (HSTS goes on https answers only). On the configured middleware:
/// <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c> count only for a caller in the network (also written as an IPv4-mapped IPv6
/// address) and only one hop deep. Behind a unix domain socket only a connection without an IP address (the socket) sets them; a
/// connection from loopback or any other address keeps its own address and scheme.
/// Also what the setup configures: exactly the public host and no empty host, and HSTS for one year with subdomains and no preload.
/// </summary>
[TestFixture]
public class InternetModeForwardedHeadersTests
{
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string PublicHost = "distill.klacks-software.ch";
    private const string ForeignProxyNetwork = "10.20.0.0/16";
    private const string DockerProxyNetwork = "172.30.0.0/24";
    private const string ProxyAddress = "172.30.0.5";
    private const string MappedProxyAddress = "::ffff:172.30.0.5";
    private const string Http = "http";
    private const string OutsideAddress = "198.51.100.7";
    private const string ClientAddress = "203.0.113.9";
    private const string SpoofedAddress = "192.0.2.44";
    private const string HostHeader = "Host";
    private const string ForwardedProtoHeader = "X-Forwarded-Proto";
    private const string ForwardedForHeader = "X-Forwarded-For";
    private const string Https = "https";
    private const string ModeKey = "Distill:Deployment:Mode";
    private const string PublicOriginKey = "Distill:Deployment:PublicOrigin";
    private const string ProxyNetworkKey = "Distill:Deployment:TrustedProxyNetwork";
    private const string InternetMode = "Internet";
    private const int HstsDays = 365;
    private const string UnixSocketUrl = "http://unix:/run/distill/api.sock";

    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), $"distill-forwarded-{Guid.NewGuid():N}");

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task The_forwarded_scheme_from_a_caller_outside_the_network_is_not_believed_on_kestrel()
    {
        const string network = ForeignProxyNetwork;
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        using var factory = DistillApiFactory.StartOnKestrel(
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), network));
        var port = new Uri(factory.KestrelAddresses.Single()).Port;
        var headers = new Dictionary<string, string> { [HostHeader] = PublicHost, [ForwardedProtoHeader] = Https };

        var response = await RawHttpClient.SendAsync(port, "GET", "/api/session", headers);

        response.Status.ShouldBe((int)HttpStatusCode.OK);
        response.Headers.ContainsKey(HeaderNames.StrictTransportSecurity).ShouldBeFalse();
    }

    [Test]
    public async Task The_public_host_alone_is_allowed_on_kestrel()
    {
        await TestDatabase.ResetAsync();
        using var factory = DistillApiFactory.StartOnKestrel(
            settings: InternetModeApiTests.InternetSettings(Path.Combine(_folder, SetupCodeRules.FileName), DockerProxyNetwork));
        var port = new Uri(factory.KestrelAddresses.Single()).Port;

        (await RawHttpClient.SendAsync(port, "GET", "/api/session")).Status.ShouldBe((int)HttpStatusCode.BadRequest);
        (await RawHttpClient.SendAsync(port, "GET", "/api/session", new Dictionary<string, string> { [HostHeader] = PublicHost }))
            .Status.ShouldBe((int)HttpStatusCode.OK);
    }

    [TestCase(ProxyAddress, ClientAddress, ClientAddress)]
    [TestCase(MappedProxyAddress, ClientAddress, ClientAddress)]
    [TestCase(OutsideAddress, ClientAddress, OutsideAddress)]
    [TestCase(ProxyAddress, SpoofedAddress + ", " + ClientAddress, ClientAddress)]
    public async Task The_client_address_comes_from_the_trusted_proxy_only_and_one_hop_deep(string caller, string forwardedFor, string expected)
    {
        await using var app = BuildInternetApp();
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(caller);
        context.Request.Headers[ForwardedForHeader] = forwardedFor;
        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask, NullLoggerFactory.Instance, app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>());

        await middleware.Invoke(context);

        context.Connection.RemoteIpAddress.ShouldBe(IPAddress.Parse(expected));
    }

    [TestCase(ProxyAddress, Https)]
    [TestCase(MappedProxyAddress, Https)]
    [TestCase(OutsideAddress, Http)]
    public async Task The_scheme_comes_from_the_trusted_proxy_only(string caller, string expected)
    {
        await using var app = BuildInternetApp();
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(caller);
        context.Request.Scheme = Http;
        context.Request.Headers[ForwardedProtoHeader] = Https;
        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask, NullLoggerFactory.Instance, app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>());

        await middleware.Invoke(context);

        context.Request.Scheme.ShouldBe(expected);
    }

    [TestCase(null, ClientAddress, Https)]
    [TestCase("127.0.0.1", "127.0.0.1", Http)]
    [TestCase("::1", "::1", Http)]
    [TestCase(ProxyAddress, ProxyAddress, Http)]
    public async Task Behind_a_unix_socket_only_a_connection_without_an_ip_address_counts_as_the_proxy_and_sets_the_forwarded_headers(
        string? caller, string expectedAddress, string expectedScheme)
    {
        await using var app = BuildInternetApp(proxyNetwork: null, urls: UnixSocketUrl);
        app.UseDistillForwardedHeaders();
        var pipeline = ((IApplicationBuilder)app).Build();
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = caller is null ? null : IPAddress.Parse(caller);
        context.Request.Scheme = Http;
        context.Request.Headers[ForwardedForHeader] = SpoofedAddress + ", " + ClientAddress;
        context.Request.Headers[ForwardedProtoHeader] = Https;

        await pipeline(context);

        context.Connection.RemoteIpAddress.ShouldBe(IPAddress.Parse(expectedAddress));
        context.Request.Scheme.ShouldBe(expectedScheme);
    }

    [Test]
    public async Task The_setup_allows_exactly_the_public_host_and_sends_hsts_for_a_year_without_preload()
    {
        await using var app = BuildInternetApp();

        var filtering = app.Services.GetRequiredService<IOptions<HostFilteringOptions>>().Value;
        filtering.AllowedHosts.ShouldBe([PublicHost]);
        filtering.AllowEmptyHosts.ShouldBeFalse();
        var forwarded = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        forwarded.ForwardLimit.ShouldBe(DeploymentDefaults.ForwardLimit);
        forwarded.KnownProxies.ShouldBeEmpty();
        forwarded.KnownIPNetworks.ShouldBe([System.Net.IPNetwork.Parse(DockerProxyNetwork)]);
        forwarded.ForwardedHeaders.ShouldBe(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        var hsts = app.Services.GetRequiredService<IOptions<HstsOptions>>().Value;
        hsts.MaxAge.ShouldBe(TimeSpan.FromDays(HstsDays));
        hsts.IncludeSubDomains.ShouldBeTrue();
        hsts.Preload.ShouldBeFalse();
    }

    private static WebApplication BuildInternetApp(string? proxyNetwork = DockerProxyNetwork, string? urls = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration[ModeKey] = InternetMode;
        builder.Configuration[PublicOriginKey] = PublicOrigin;
        builder.Configuration[ProxyNetworkKey] = proxyNetwork;
        if (urls is not null)
        {
            builder.Configuration[DeploymentDefaults.UrlsKey] = urls;
        }

        builder.AddDistillDeployment();
        return builder.Build();
    }
}
