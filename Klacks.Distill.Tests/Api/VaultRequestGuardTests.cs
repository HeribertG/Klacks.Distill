// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The request guard and the vault's device routes. A browser extension's requests are not same-origin with Distill, so exactly the
/// canonical prefix <c>/api/vault/device</c> skips the guard's cross-site rule and, in the internet mode, its foreign-origin rule; the
/// header rule for writes stays. The exemption is exact: another letter case, a doubled slash, the owner's <c>/api/vault/devices</c> and
/// a longer first word are refused as before; so are an encoded slash (<c>device%2Fvault</c>) and dot segments
/// (<c>device/../devices</c>, <c>device/%2E%2E/devices</c>), which real Kestrel either keeps as one segment or resolves to a path outside
/// the prefix before the guard runs, for the owner's cookie and for a device token alike. The exemption is safe only while every route
/// below the prefix takes nothing but the device token (or is the anonymous pairing, which needs an extension origin); a route there
/// that accepts the owner's cookie fails the last test. The owner routes of the vault keep the whole guard: the pairing code is refused cross-site like every other owner write.
/// </summary>
[TestFixture]
public class VaultRequestGuardTests
{
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string UpperCasePath = "/API/vault/device/vault";
    private const string DoubledSlashPath = "//api/vault/device/vault";
    private const string OwnerDevicesPath = "/api/vault/devices";
    private const string OwnerPairingCodePath = "/api/vault/pairing-code";
    private const string LongerWordPath = "/api/vaultx";
    private const string WrongGuardHeaderValue = "0";
    private const string GetMethod = "GET";
    private const string BearerFormat = "Bearer {0}";
    private const string DevicePrefix = "/api/vault/device";
    private const string DevicePolicyName = "DistillVaultDevicePolicy";
    private const char PathSeparator = '/';
    private const string CatchAllTemplate = "api/vault/device/{**rest}";
    private const int DeviceRouteCount = 7;
    private const string EncodedSlashPath = "/api/vault/device%2Fvault";
    private const string LowerEncodedSlashPath = "/api/vault/device%2fvault";
    private const string DotSegmentOwnerPath = "/api/vault/device/../devices";
    private const string EncodedDotSegmentOwnerPath = "/api/vault/device/%2E%2E/devices";
    private const string DotSegmentNotesPath = "/api/vault/device/../notes";
    private const string DoubleDotSegmentNotesPath = "/api/vault/device/../../notes";
    private const string CookieHeader = "Cookie";
    private const string LoginPath = "/api/session/login";
    private const char CookieAttributeSeparator = ';';

    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = DistillApiFactory.StartOnKestrel();
        _client = VaultApiTestSupport.CreateExtensionClient(_factory);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_device_write_with_cross_site_fetch_metadata_passes_the_guard()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var response = await _client.SendAsync(CrossSite(VaultApiTestSupport.Request(
            HttpMethod.Put, VaultApiTestSupport.KeyPath, plainKey, VaultApiTestSupport.KeyBody())));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_device_read_with_cross_site_fetch_metadata_passes_the_guard()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var response = await _client.SendAsync(CrossSite(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey)));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_pairing_with_cross_site_fetch_metadata_passes_the_guard()
    {
        await VaultApiTestSupport.SeedPairingCodeAsync();

        var response = await _client.SendAsync(CrossSite(VaultApiTestSupport.Request(
            HttpMethod.Post,
            VaultApiTestSupport.PairPath,
            body: new { code = VaultApiTestSupport.PairingCode, deviceName = VaultApiTestSupport.DeviceName })));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [TestCase(UpperCasePath)]
    [TestCase(LongerWordPath)]
    public async Task The_exemption_is_exact_for_another_letter_case_and_a_longer_word(string path)
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);

        var response = await _client.SendAsync(CrossSite(VaultApiTestSupport.Request(HttpMethod.Get, path, plainKey)));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_exemption_is_exact_for_a_doubled_slash()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);
        var port = new Uri(_factory.KestrelAddresses.Single()).Port;

        var response = await RawHttpClient.SendAsync(port, GetMethod, DoubledSlashPath, new Dictionary<string, string>
        {
            [HeaderNames.Authorization] = string.Format(BearerFormat, plainKey),
            [RequestGuardHeaders.FetchSiteHeaderName] = RequestGuardHeaders.CrossSiteValue,
            [RequestGuardHeaders.RequiredHeaderName] = RequestGuardHeaders.RequiredHeaderValue,
        });

        response.Status.ShouldBe((int)HttpStatusCode.Forbidden);
        response.Body.ShouldBeEmpty();
    }

    [TestCase(EncodedSlashPath)]
    [TestCase(LowerEncodedSlashPath)]
    [TestCase(DotSegmentOwnerPath)]
    [TestCase(EncodedDotSegmentOwnerPath)]
    [TestCase(DotSegmentNotesPath)]
    [TestCase(DoubleDotSegmentNotesPath)]
    public async Task An_encoded_slash_or_a_dot_segment_is_not_exempt_for_the_owner_cookie_or_the_device_token(string rawPath)
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);
        var port = new Uri(_factory.KestrelAddresses.Single()).Port;
        var cookie = await OwnerCookieAsync();

        var withCookie = await RawHttpClient.SendAsync(port, GetMethod, rawPath, new Dictionary<string, string>
        {
            [CookieHeader] = cookie,
            [RequestGuardHeaders.FetchSiteHeaderName] = RequestGuardHeaders.CrossSiteValue,
        });
        var withToken = await RawHttpClient.SendAsync(port, GetMethod, rawPath, new Dictionary<string, string>
        {
            [HeaderNames.Authorization] = string.Format(BearerFormat, plainKey),
            [RequestGuardHeaders.FetchSiteHeaderName] = RequestGuardHeaders.CrossSiteValue,
        });

        withCookie.Status.ShouldBe((int)HttpStatusCode.Forbidden, rawPath);
        withCookie.Body.ShouldBeEmpty(rawPath);
        withToken.Status.ShouldBe((int)HttpStatusCode.Forbidden, rawPath);
        withToken.Body.ShouldBeEmpty(rawPath);
    }

    [Test]
    public async Task The_exemption_does_not_reach_the_owner_route_of_the_devices()
    {
        using var owner = await _factory.CreateSignedInClientAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, OwnerDevicesPath);
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        var response = await owner.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_exemption_does_not_reach_the_owners_pairing_code()
    {
        using var owner = await _factory.CreateSignedInClientAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, OwnerPairingCodePath);
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        var response = await owner.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        await using var context = TestDatabase.CreateContext();
        (await context.ChannelVaults.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_device_write_without_the_guard_header_is_403_and_a_read_needs_none()
    {
        var plainKey = await VaultApiTestSupport.PairAsync(_client);
        using var wrongValue = VaultApiTestSupport.Request(
            HttpMethod.Put, VaultApiTestSupport.KeyPath, plainKey, VaultApiTestSupport.KeyBody(), guardHeader: false);
        wrongValue.Headers.Add(RequestGuardHeaders.RequiredHeaderName, WrongGuardHeaderValue);

        var withoutHeader = await _client.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Put, VaultApiTestSupport.KeyPath, plainKey, VaultApiTestSupport.KeyBody(), guardHeader: false));
        var withWrongValue = await _client.SendAsync(wrongValue);
        var read = await _client.SendAsync(VaultApiTestSupport.Request(
            HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey, guardHeader: false));

        withoutHeader.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await withoutHeader.Content.ReadAsStringAsync()).ShouldBeEmpty();
        withWrongValue.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await VaultApiTestSupport.ReadJsonAsync(read)).GetProperty("initialized").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task In_the_internet_mode_the_pairing_and_a_device_write_with_the_extension_origin_pass_the_guard()
    {
        await TestDatabase.RemoveOwnerAsync();
        var folder = Path.Combine(Path.GetTempPath(), $"distill-vault-internet-{Guid.NewGuid():N}");
        try
        {
            using var factory = new DistillApiFactory(
                settings: InternetModeApiTests.InternetSettings(Path.Combine(folder, SetupCodeRules.FileName), ProxyNetwork));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri(PublicOrigin),
                AllowAutoRedirect = false,
                HandleCookies = false,
            });

            var plainKey = await VaultApiTestSupport.PairAsync(client);
            var write = await client.SendAsync(VaultApiTestSupport.Request(
                HttpMethod.Put, VaultApiTestSupport.KeyPath, plainKey, VaultApiTestSupport.KeyBody()));
            var read = await client.SendAsync(VaultApiTestSupport.Request(HttpMethod.Get, VaultApiTestSupport.VaultPath, plainKey, origin: null));

            write.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            read.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await VaultApiTestSupport.ReadJsonAsync(read)).GetProperty("keyVersion").GetInt32().ShouldBe(1);
        }
        finally
        {
            await TestDatabase.RemoveOwnerAsync();
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Test]
    public void Every_route_below_the_exempt_prefix_takes_only_the_device_token_or_is_the_pairing()
    {
        var exempt = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => (PathSeparator + endpoint.RoutePattern.RawText!.TrimStart(PathSeparator))
                .StartsWith(DevicePrefix + PathSeparator, StringComparison.OrdinalIgnoreCase))
            .ToList();

        exempt.Count.ShouldBe(DeviceRouteCount);
        var anonymous = exempt.Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null).ToList();
        anonymous.Select(endpoint => PathSeparator + endpoint.RoutePattern.RawText!.TrimStart(PathSeparator)).ShouldBe([VaultApiTestSupport.PairPath]);
        exempt.Select(endpoint => endpoint.RoutePattern.RawText!.TrimStart(PathSeparator)).ShouldContain(CatchAllTemplate);
        foreach (var endpoint in exempt.Except(anonymous))
        {
            var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy).ToList();
            policies.ShouldBe([DevicePolicyName], ignoreOrder: false, endpoint.RoutePattern.RawText);
        }
    }

    private async Task<string> OwnerCookieAsync()
    {
        using var owner = await _factory.CreateSignedInClientAsync();
        using var client = _factory.CreateGuardedClient();
        var response = await client.PostAsJsonAsync(LoginPath, new { password = DistillApiFactory.TestOwnerPassword });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return response.Headers.GetValues(HeaderNames.SetCookie).Single().Split(CookieAttributeSeparator)[0];
    }

    private static HttpRequestMessage CrossSite(HttpRequestMessage request)
    {
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);
        return request;
    }
}
