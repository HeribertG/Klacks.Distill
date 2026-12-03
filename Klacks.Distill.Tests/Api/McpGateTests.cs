// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Mcp;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The rows of the MCP status matrix that need no valid token, on the application's own guard, gate, sign-in and SDK endpoint
/// (<see cref="McpPipelineTestHost"/>, no database): the guard refuses cross-site, a foreign origin and every MCP-looking path except the
/// exact <c>/mcp</c> without the custom header; the gate answers 404 while MCP is off or forbidden by the configuration, 405 with
/// <c>Allow: POST</c> for any other method (never the UI fallback), 413 for a body over 64 KB by length or chunked; every answer is empty
/// and carries <c>Cache-Control: no-store</c>.
/// </summary>
[TestFixture]
public class McpGateTests
{
    private const string Path = "/mcp";
    private const string ForeignOrigin = "https://evil.example";
    private const string AllowedOrigin = "https://tool.example";
    private const string SmallBody = "{}";
    private const string LocalOrigin = "http://localhost";

    private McpPipelineTestHost _host = null!;

    [SetUp]
    public async Task SetUp() => _host = await McpPipelineTestHost.StartAsync(allowedOrigins: [AllowedOrigin]);

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [TestCase("POST")]
    [TestCase("GET")]
    [TestCase("HEAD")]
    [TestCase("DELETE")]
    [TestCase("OPTIONS")]
    public async Task While_the_switch_is_off_every_method_is_404_with_an_empty_body_and_no_store(string method)
    {
        var response = await SendAsync(new HttpMethod(method), Path);

        await ShouldBeEmptyAsync(response, HttpStatusCode.NotFound);
    }

    [TestCase("/MCP")]
    [TestCase("/mcp/")]
    public async Task While_the_switch_is_off_a_routed_variant_with_the_guard_header_is_404(string path)
    {
        var response = await SendAsync(HttpMethod.Post, path, guarded: true);

        await ShouldBeEmptyAsync(response, HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Forbidden_by_the_configuration_is_404_even_with_the_switch_on()
    {
        await using var host = await McpPipelineTestHost.StartAsync(allowedByConfiguration: false);
        host.Settings.Enabled = true;
        var (plainKey, _) = host.Tokens.Add(host.NowUtc);
        using var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = McpPipelineTestHost.JsonBody() };
        request.Headers.Add(HeaderNames.Authorization, $"Bearer {plainKey}");

        var response = await host.Client.SendAsync(request);

        await ShouldBeEmptyAsync(response, HttpStatusCode.NotFound);
    }

    [TestCase("GET")]
    [TestCase("HEAD")]
    [TestCase("DELETE")]
    [TestCase("OPTIONS")]
    public async Task With_the_switch_on_any_method_but_post_is_405_with_allow_post_and_never_the_ui(string method)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(new HttpMethod(method), Path);

        await ShouldBeEmptyAsync(response, HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe([HttpMethods.Post]);
    }

    [Test]
    public async Task The_ui_fallback_still_answers_other_paths_so_the_405_comes_from_the_gate()
    {
        var response = await _host.Client.GetAsync("/notes/today");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(McpPipelineTestHost.UiFallbackBody);
    }

    [Test]
    public async Task A_body_over_the_limit_by_its_length_is_413()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, Path, content: new ByteArrayContent(new byte[McpDefaults.MaxRequestBodyBytes + 1]));

        await ShouldBeEmptyAsync(response, HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task A_chunked_body_over_the_limit_is_413()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, Path, content: new ChunkedByteContent(new byte[McpDefaults.MaxRequestBodyBytes + 1]));

        await ShouldBeEmptyAsync(response, HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task A_chunked_body_within_the_limit_passes_the_gate_and_meets_the_sign_in()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, Path, content: new ChunkedByteContent(Encoding.UTF8.GetBytes(SmallBody)));

        await ShouldBeEmptyAsync(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_body_of_exactly_the_limit_passes_the_gate()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, Path, content: new ByteArrayContent(new byte[McpDefaults.MaxRequestBodyBytes]));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("POST")]
    [TestCase("DELETE")]
    public async Task The_exact_path_needs_no_guard_header(string method)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(new HttpMethod(method), Path);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [TestCase("/mcp/")]
    [TestCase("//mcp")]
    [TestCase("/mcp/x")]
    [TestCase("/MCP")]
    public async Task Every_other_mcp_looking_path_without_the_guard_header_is_403(string path)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, path);

        await ShouldBeEmptyAsync(response, HttpStatusCode.Forbidden, expectNoStore: false);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_cross_site_post_is_403_whether_the_switch_is_on_or_off(bool enabled)
    {
        _host.Settings.Enabled = enabled;
        using var request = new HttpRequestMessage(HttpMethod.Post, Path);
        request.Headers.Add(RequestGuardHeaders.FetchSiteHeaderName, RequestGuardHeaders.CrossSiteValue);

        var response = await _host.Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_foreign_origin_is_403_whether_the_switch_is_on_or_off(bool enabled)
    {
        _host.Settings.Enabled = enabled;

        var response = await SendAsync(HttpMethod.Post, Path, origin: ForeignOrigin);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task An_allowed_origin_passes_to_the_sign_in()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, Path, origin: AllowedOrigin);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Two_origin_values_are_403()
    {
        _host.Settings.Enabled = true;
        using var request = new HttpRequestMessage(HttpMethod.Post, Path);
        request.Headers.TryAddWithoutValidation(HeaderNames.Origin, [AllowedOrigin, AllowedOrigin]);

        var response = await _host.Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase("/MCP")]
    [TestCase("/mcp/")]
    public async Task A_routed_variant_with_the_guard_header_and_a_foreign_origin_is_403_at_the_gate(string path)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, path, guarded: true, origin: ForeignOrigin);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase("/MCP")]
    [TestCase("/mcp/")]
    public async Task A_routed_variant_with_the_guard_header_meets_the_sign_in_like_the_exact_path(string path)
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, path, guarded: true);

        await ShouldBeEmptyAsync(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_double_slash_path_with_the_guard_header_is_held_to_the_token_like_mcp()
    {
        _host.Settings.Enabled = true;

        var response = await SendAsync(HttpMethod.Post, "//mcp", guarded: true);

        await ShouldBeEmptyAsync(response, HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Select(value => value.ToString()).ShouldBe([McpRoutes.BearerChallenge]);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, bool guarded = false, string? origin = null, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(LocalOrigin + path)) { Content = content ?? (method == HttpMethod.Post ? McpPipelineTestHost.JsonBody() : null) };
        if (request.Content is not null && request.Content.Headers.ContentType is null)
        {
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(McpPipelineTestHost.JsonMediaType);
        }
        if (guarded)
        {
            request.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        }

        if (origin is not null)
        {
            request.Headers.Add(HeaderNames.Origin, origin);
        }

        return await _host.Client.SendAsync(request);
    }

    private static async Task ShouldBeEmptyAsync(HttpResponseMessage response, HttpStatusCode status, bool expectNoStore = true)
    {
        response.StatusCode.ShouldBe(status);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
        if (expectNoStore)
        {
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        }
    }
}
