// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Constants;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The call limit of the MCP endpoint on the application's own pipeline (no database): sixty calls of one token in a window pass, the
/// sixty-first is 429 with an empty body and no-store; a second token has its own window and is not affected; a call that fails
/// authentication is not counted against a token.
/// </summary>
[TestFixture]
public class McpRateLimitTests
{
    private const string Path = "/mcp";

    private McpPipelineTestHost _host = null!;

    [SetUp]
    public async Task SetUp()
    {
        _host = await McpPipelineTestHost.StartAsync();
        _host.Settings.Enabled = true;
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task The_calls_in_the_limit_pass_and_the_next_one_is_429_without_a_body()
    {
        var (plainKey, _) = _host.Tokens.Add(_host.NowUtc);

        for (var call = 0; call < McpDefaults.CallsPerMinute; call++)
        {
            (await PostAsync(plainKey)).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        var refused = await PostAsync(plainKey);

        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await refused.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
        refused.Headers.CacheControl?.NoStore.ShouldBe(true);
    }

    [Test]
    public async Task Another_token_has_its_own_window()
    {
        var (first, _) = _host.Tokens.Add(_host.NowUtc);
        var (second, _) = _host.Tokens.Add(_host.NowUtc);
        for (var call = 0; call <= McpDefaults.CallsPerMinute; call++)
        {
            await PostAsync(first);
        }

        (await PostAsync(first)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await PostAsync(second)).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task A_failed_sign_in_is_never_counted_against_a_token()
    {
        var (plainKey, _) = _host.Tokens.Add(_host.NowUtc);
        for (var call = 0; call < McpDefaults.UnauthorizedFailuresPerWindow - 1; call++)
        {
            (await PostAsync("distill_mcp_unknown")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        for (var call = 0; call < McpDefaults.CallsPerMinute; call++)
        {
            (await PostAsync(plainKey)).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }
    }

    private async Task<HttpResponseMessage> PostAsync(string plainKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = McpPipelineTestHost.JsonBody() };
        request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, $"Bearer {plainKey}");
        return await _host.Client.SendAsync(request);
    }
}
