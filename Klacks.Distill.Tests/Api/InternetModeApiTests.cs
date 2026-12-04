// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The internet mode on the real application (test server): only the public host is answered (any other, also localhost, is 400),
/// HSTS is sent on https answers, a write with a foreign <c>Origin</c> is 403, the setup needs the one-time code from the code file and
/// answers 404 once an owner exists, and MCP is off for good: <c>/mcp</c> is 404 even with the switch stored on, and the switch and the
/// token creation are refused with <c>NotAvailableInInternetMode</c>. The local mode keeps its answers (no HSTS, setup 409, no code
/// file). A configuration the start check refuses stops the start.
/// </summary>
[TestFixture]
public class InternetModeApiTests
{
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string ForeignOrigin = "https://evil.example";
    private const string StatePath = "/api/session";
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string McpPath = "/mcp";
    private const string McpSettingsPath = "/api/mcp/settings";
    private const string McpTokensPath = "/api/mcp/tokens";
    private const string Password = "internet-mode-password-4a8c";
    private const string ExpectedHsts = "max-age=31536000; includeSubDomains";
    private const string NullOrigin = "null";
    private const string McpLabel = "laptop";
    private const string JsonMediaType = "application/json";
    private const string ModeKey = "Distill:Deployment:Mode";
    private const string PublicOriginKey = "Distill:Deployment:PublicOrigin";
    private const string ProxyNetworkKey = "Distill:Deployment:TrustedProxyNetwork";
    private const string SetupCodePathKey = "Distill:Deployment:SetupCodePath";
    private const string ProxyNetwork = "172.30.0.0/24";

    private string _folder = null!;
    private string _codeFile = null!;
    private DistillApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"distill-internet-{Guid.NewGuid():N}");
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

    [TestCase("https://evil.example/")]
    [TestCase("https://localhost/")]
    [TestCase("http://127.0.0.1/")]
    public async Task Any_host_but_the_public_one_is_400(string baseAddress)
    {
        using var client = StartInternet().CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(baseAddress) });

        var response = await client.GetAsync(StatePath);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task The_public_host_is_answered_with_hsts_and_the_setup_asks_for_the_code()
    {
        using var client = PublicClient(StartInternet());

        var response = await client.GetAsync(StatePath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.GetValues(HeaderNames.StrictTransportSecurity).Single().ShouldBe(ExpectedHsts);
        var state = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        state.GetProperty("state").GetString().ShouldBe(nameof(SessionState.SetupRequired));
        state.GetProperty("setupCodeRequired").GetBoolean().ShouldBeTrue();
        File.Exists(_codeFile).ShouldBeTrue();
    }

    [Test]
    public async Task The_local_mode_sends_no_hsts_writes_no_code_file_and_asks_for_no_code()
    {
        _factory = new DistillApiFactory(settings: new Dictionary<string, string?> { [SetupCodePathKey] = _codeFile });
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost/") });

        var response = await client.GetAsync(StatePath);

        response.Headers.Contains(HeaderNames.StrictTransportSecurity).ShouldBeFalse();
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("setupCodeRequired").GetBoolean().ShouldBeFalse();
        File.Exists(_codeFile).ShouldBeFalse();
    }

    [TestCase(ForeignOrigin)]
    [TestCase(NullOrigin)]
    [TestCase("http://distill.klacks-software.ch")]
    [TestCase("https://distill.klacks-software.ch:8443")]
    public async Task A_write_with_a_foreign_origin_is_403(string origin)
    {
        using var client = PublicClient(StartInternet());

        var response = await SendAsync(client, HttpMethod.Post, LoginPath, new { password = Password }, origin);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    [TestCase(PublicOrigin)]
    [TestCase("HTTPS://Distill.Klacks-Software.ch")]
    [TestCase(null)]
    public async Task A_write_with_the_public_origin_or_without_one_passes_the_guard(string? origin)
    {
        using var client = PublicClient(StartInternet());

        var response = await SendAsync(client, HttpMethod.Post, LoginPath, new { password = Password }, origin);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_read_with_a_foreign_origin_is_not_refused_by_the_origin_rule()
    {
        using var client = PublicClient(StartInternet());
        using var request = new HttpRequestMessage(HttpMethod.Get, StatePath);
        request.Headers.Add(HeaderNames.Origin, ForeignOrigin);

        (await client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_setup_needs_the_code_from_the_file_and_is_404_once_the_owner_exists()
    {
        using var client = PublicClient(StartInternet());
        var code = File.ReadAllText(_codeFile).Trim();
        _factory!.Logs.AllText.Count(text => text.Contains(code, StringComparison.Ordinal)).ShouldBe(1);

        (await SetupAsync(client, null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SetupAsync(client, "AAAA-AAAA-AAAA-AAAA")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SetupAsync(client, code.ToLowerInvariant())).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        File.Exists(_codeFile).ShouldBeFalse();
        (await SetupAsync(client, code)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var state = JsonDocument.Parse(await client.GetStringAsync(StatePath)).RootElement;
        state.GetProperty("state").GetString().ShouldBe(nameof(SessionState.SignedIn));
        state.GetProperty("setupCodeRequired").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_local_mode_still_answers_409_to_a_second_setup()
    {
        _factory = new DistillApiFactory();
        using var client = _factory.CreateGuardedClient();
        (await client.PostAsJsonAsync(SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.PostAsJsonAsync(SetupPath, new { password = Password })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Mcp_is_404_even_with_the_switch_stored_on_and_its_writes_are_refused()
    {
        var factory = StartInternet();
        using var client = PublicClient(factory);
        (await SetupAsync(client, File.ReadAllText(_codeFile).Trim())).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMcpSettingsRepository>()
                .SetEnabledAsync(true, DateTime.UtcNow, CancellationToken.None);
        }

        using var mcp = new HttpRequestMessage(HttpMethod.Post, McpPath) { Content = new StringContent("{}", System.Text.Encoding.UTF8, JsonMediaType) };
        (await client.SendAsync(mcp)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var settings = JsonDocument.Parse(await client.GetStringAsync(McpSettingsPath)).RootElement;
        settings.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        settings.GetProperty("internetMode").GetBoolean().ShouldBeTrue();

        var switchOn = await SendAsync(client, HttpMethod.Put, McpSettingsPath, new { enabled = true }, null);
        switchOn.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await ShouldNameAsync(switchOn, nameof(UpdateMcpSettingsResult.NotAvailableInInternetMode));

        var create = await SendAsync(client, HttpMethod.Post, McpTokensPath, new { label = McpLabel }, null);
        create.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await ShouldNameAsync(create, nameof(CreateMcpTokenResult.NotAvailableInInternetMode));
        JsonDocument.Parse(await client.GetStringAsync(McpTokensPath)).RootElement.GetArrayLength().ShouldBe(0);
    }

    [Test]
    public void A_configuration_the_start_check_refuses_stops_the_start()
    {
        _factory = new DistillApiFactory(settings: new Dictionary<string, string?>
        {
            [ModeKey] = nameof(DeploymentMode.Internet),
            [ProxyNetworkKey] = ProxyNetwork,
        });

        var failure = Should.Throw<Exception>(() => _factory.CreateClient());

        failure.ToString().ShouldContain(InternetModeStartupCheck.PublicOriginProblem);
    }

    [Test]
    public void A_mode_name_the_configuration_cannot_read_stops_the_start()
    {
        _factory = new DistillApiFactory(settings: new Dictionary<string, string?> { [ModeKey] = "Internt" });

        Should.Throw<Exception>(() => _factory.CreateClient());
    }

    private DistillApiFactory StartInternet()
    {
        _factory = new DistillApiFactory(settings: InternetSettings(_codeFile, ProxyNetwork));
        return _factory;
    }

    internal static Dictionary<string, string?> InternetSettings(string codeFile, string proxyNetwork) => new()
    {
        [ModeKey] = nameof(DeploymentMode.Internet),
        [PublicOriginKey] = PublicOrigin,
        [ProxyNetworkKey] = proxyNetwork,
        [SetupCodePathKey] = codeFile,
    };

    private static HttpClient PublicClient(DistillApiFactory factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        return client;
    }

    private static Task<HttpResponseMessage> SetupAsync(HttpClient client, string? code) =>
        SendAsync(client, HttpMethod.Post, SetupPath, new { password = Password, setupCode = code }, null);

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, object body, string? origin)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        if (origin is not null)
        {
            request.Headers.Add(HeaderNames.Origin, origin);
        }

        return await client.SendAsync(request);
    }

    private static async Task ShouldNameAsync(HttpResponseMessage response, string result) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("result").GetString().ShouldBe(result);
}
