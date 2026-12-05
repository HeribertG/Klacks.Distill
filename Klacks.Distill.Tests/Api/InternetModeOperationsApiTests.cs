// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The operation pieces of the internet mode on the real application (delivery L5): the flood brake answers 429 with
/// <c>Retry-After</c> after <see cref="SessionRateLimit.PermitsPerWindow"/> sign-in requests per address and never in the local mode;
/// a proxy on the same server is trusted over the unix domain socket the API listens on alone, so its forwarded scheme and client
/// address count (each forwarded client has its own window), while a loopback proxy network or a socket next to a TCP port stops the
/// start; and the start stops without a key ring certificate or with a key
/// in the folder that no certificate protects.
/// </summary>
[TestFixture]
public class InternetModeOperationsApiTests
{
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string PublicHost = "distill.klacks-software.ch";
    private const string LoginPath = "/api/session/login";
    private const string StatePath = "/api/session";
    private const string DockerProxyNetwork = "172.30.0.0/24";
    private const string LoopbackProxyNetwork = "127.0.0.1/32";
    private const string FirstClient = "203.0.113.9";
    private const string SecondClient = "198.51.100.7";
    private const string ForwardedForHeader = "X-Forwarded-For";
    private const string ForwardedProtoHeader = "X-Forwarded-Proto";
    private const string Https = "https";
    private const string Password = "operations-password-5d1e";
    private const string PlainKeyFile = "key-00000000-0000-0000-0000-000000000001.xml";
    private const string PlainKeyContent = "<key id=\"00000000-0000-0000-0000-000000000001\" version=\"1\"><descriptor /></key>";
    private const int LocalRequests = SessionRateLimit.PermitsPerWindow + 10;

    private string _folder = null!;
    private string _codeFile = null!;
    private DistillApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"distill-operations-{Guid.NewGuid():N}");
        _codeFile = Path.Combine(_folder, SetupCodeRules.FileName);
    }

    [TearDown]
    public async Task TearDown()
    {
        _factory?.Dispose();
        _factory = null;
        await TestDatabase.RemoveOwnerAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public async Task The_flood_brake_answers_429_with_retry_after_once_the_window_is_used_up()
    {
        _factory = new DistillApiFactory(settings: InternetModeApiTests.InternetSettings(_codeFile, DockerProxyNetwork));
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);

        for (var request = 0; request < SessionRateLimit.PermitsPerWindow; request++)
        {
            (await client.PostAsJsonAsync(LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }

        var refused = await client.PostAsJsonAsync(LoginPath, new { password = Password });
        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        int.Parse(refused.Headers.GetValues(HeaderNames.RetryAfter).Single()).ShouldBeInRange(1, SessionRateLimit.WindowSeconds);
        (await client.GetAsync(StatePath)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_local_mode_has_no_flood_brake()
    {
        _factory = new DistillApiFactory();
        using var client = _factory.CreateGuardedClient();

        for (var request = 0; request < LocalRequests; request++)
        {
            (await client.PostAsJsonAsync(LoginPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }
    }

    [Test]
    public async Task A_proxy_on_the_unix_socket_is_trusted_and_every_forwarded_client_has_its_own_window()
    {
        var socket = UnixSocketHttp.SocketPathIn(_folder);
        _factory = DistillApiFactory.StartOnUnixSocket(socket, InternetModeApiTests.InternetSettings(_codeFile, null));
        using var client = UnixSocketHttp.Client(socket, PublicHost);

        var state = await SendAsync(client, HttpMethod.Get, StatePath, FirstClient);
        state.StatusCode.ShouldBe(HttpStatusCode.OK);
        state.Headers.Contains(HeaderNames.StrictTransportSecurity).ShouldBeTrue();

        for (var request = 0; request < SessionRateLimit.PermitsPerWindow; request++)
        {
            (await SendAsync(client, HttpMethod.Post, LoginPath, FirstClient)).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        (await SendAsync(client, HttpMethod.Post, LoginPath, FirstClient)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await SendAsync(client, HttpMethod.Post, LoginPath, SecondClient)).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public void A_proxy_on_the_unix_socket_configures_no_proxy_address_or_network()
    {
        var settings = InternetModeApiTests.InternetSettings(_codeFile, null);
        settings[DeploymentDefaults.UrlsKey] = UnixSocketHttp.UrlOf(UnixSocketHttp.SocketPathIn(_folder));
        _factory = new DistillApiFactory(settings: settings);
        using var client = _factory.CreateClient();

        var forwarded = _factory.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        forwarded.KnownIPNetworks.ShouldBeEmpty();
        forwarded.KnownProxies.ShouldBeEmpty();
    }

    [Test]
    public void A_loopback_proxy_stops_the_start_although_the_api_listens_on_this_computer_alone()
    {
        _factory = new DistillApiFactory(settings: InternetModeApiTests.InternetSettings(_codeFile, LoopbackProxyNetwork));

        Should.Throw<Exception>(() => _factory.CreateClient()).ToString().ShouldContain(InternetModeStartupCheck.LoopbackProxyProblem);
    }

    [Test]
    public void A_unix_socket_next_to_a_tcp_port_stops_the_start()
    {
        var settings = InternetModeApiTests.InternetSettings(_codeFile, null);
        settings[DeploymentDefaults.UrlsKey] = UnixSocketHttp.UrlOf(UnixSocketHttp.SocketPathIn(_folder));
        settings[DeploymentDefaults.HttpPortsKey] = "8080";
        _factory = new DistillApiFactory(settings: settings);

        Should.Throw<Exception>(() => _factory.CreateClient()).ToString().ShouldContain(InternetModeStartupCheck.MixedListenersProblem);
    }

    [Test]
    public void The_start_stops_without_a_key_ring_certificate()
    {
        var settings = InternetModeApiTests.InternetSettings(_codeFile, DockerProxyNetwork);
        settings[DataProtectionSetup.CertificatePathKey] = null;
        _factory = new DistillApiFactory(settings: settings);

        Should.Throw<Exception>(() => _factory.CreateClient()).ToString().ShouldContain(KeyRingProtectionCheck.CertificateMissingProblem);
    }

    [Test]
    public void The_start_stops_with_a_key_in_the_folder_that_no_certificate_protects()
    {
        var keyRing = Path.Combine(_folder, "keyring");
        Directory.CreateDirectory(keyRing);
        File.WriteAllText(Path.Combine(keyRing, PlainKeyFile), PlainKeyContent);
        _factory = new DistillApiFactory(
            keyRingPath: keyRing, settings: InternetModeApiTests.InternetSettings(_codeFile, DockerProxyNetwork));

        Should.Throw<Exception>(() => _factory.CreateClient()).ToString().ShouldContain(KeyRingProtectionCheck.UnprotectedKeyProblem);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string forwardedFor)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add(ForwardedForHeader, forwardedFor);
        request.Headers.Add(ForwardedProtoHeader, Https);
        request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        return await client.SendAsync(request);
    }
}
