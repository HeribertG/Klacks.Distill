// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Presentation.Mcp;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The sign-in rows of the MCP status matrix on the application's own pipeline (<see cref="McpPipelineTestHost"/>, no database), with
/// the switch on: without a token, with a malformed, unknown, revoked or expired token the answer is the same 401 with
/// <c>WWW-Authenticate: Bearer</c> and an empty body; a valid token reaches the SDK; a valid token opens no other route; the last use is
/// written once a minute; after 20 failures from one client a further failure is 429 while a valid token from the same client still
/// passes (all local tools share one address); the MCP policy
/// accepts only the token scheme and the fallback policy only the cookie. The rows that need the database (the session cookie on
/// <c>/mcp</c>, the stored token) are in <see cref="McpApplicationWiringTests"/>.
/// </summary>
[TestFixture]
public class McpEndpointAuthTests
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
    public async Task Without_a_token_the_answer_is_401_with_a_bare_bearer_challenge()
    {
        var response = await PostAsync(authorization: null);

        await ShouldBeChallengedAsync(response);
    }

    [Test]
    public async Task A_malformed_an_unknown_a_revoked_and_an_expired_token_get_the_identical_answer()
    {
        var now = _host.NowUtc;
        var (revoked, _) = _host.Tokens.Add(now.AddDays(-1), revokedUtc: now.AddMinutes(-1));
        var (expired, _) = _host.Tokens.Add(now.AddDays(-91), expiresUtc: now.AddSeconds(-1));
        var unknown = Klacks.Distill.Api.Application.Mcp.McpTokenGenerator.Generate().PlainKey;
        var wrongPrefix = "other_mcp_" + unknown[McpDefaults.TokenPrefix.Length..] + "xx";

        foreach (var key in new[] { wrongPrefix, unknown, revoked, expired })
        {
            var response = await PostAsync($"Bearer {key}");

            await ShouldBeChallengedAsync(response);
        }
    }

    [Test]
    public async Task A_post_without_a_body_or_a_json_type_gets_the_same_bearer_challenge_and_is_counted()
    {
        using var empty = new HttpRequestMessage(HttpMethod.Post, Path);
        using var plain = new HttpRequestMessage(HttpMethod.Post, Path) { Content = new StringContent("{}") };

        await ShouldBeChallengedAsync(await _host.Client.SendAsync(empty));
        await ShouldBeChallengedAsync(await _host.Client.SendAsync(plain));
    }

    [Test]
    public async Task A_post_with_a_valid_token_but_no_json_type_is_415_with_an_empty_body()
    {
        var (plainKey, _) = _host.Tokens.Add(_host.NowUtc);
        using var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = new StringContent("{}") };
        request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, $"Bearer {plainKey}");

        var response = await _host.Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_valid_token_reaches_the_sdk()
    {
        var (plainKey, _) = _host.Tokens.Add(_host.NowUtc);

        await using var client = await _host.ConnectAsync(plainKey);

        client.ServerCapabilities.ShouldNotBeNull();
    }

    [Test]
    public async Task A_token_is_refused_on_the_next_request_after_it_was_revoked()
    {
        var (plainKey, token) = _host.Tokens.Add(_host.NowUtc);
        (await PostAsync($"Bearer {plainKey}")).StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);

        await _host.Tokens.RevokeAsync(token.Id, _host.NowUtc, CancellationToken.None);

        await ShouldBeChallengedAsync(await PostAsync($"Bearer {plainKey}"));
    }

    [Test]
    public async Task A_valid_token_opens_no_other_route()
    {
        var (plainKey, _) = _host.Tokens.Add(_host.NowUtc);
        using var request = new HttpRequestMessage(HttpMethod.Get, McpPipelineTestHost.NotesPath);
        request.Headers.Add(HeaderNames.Authorization, $"Bearer {plainKey}");

        var response = await _host.Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_last_use_is_written_once_within_a_minute_and_again_after_it()
    {
        var (plainKey, token) = _host.Tokens.Add(_host.NowUtc);

        await PostAsync($"Bearer {plainKey}");
        await PostAsync($"Bearer {plainKey}");
        _host.Tokens.LastUsedWrites.ShouldBe(1);
        _host.Tokens.LastUsedOf(token.Id).ShouldBe(_host.NowUtc);

        _host.Clock.Advance(TimeSpan.FromSeconds(McpDefaults.LastUsedWriteIntervalSeconds + 1));
        await PostAsync($"Bearer {plainKey}");

        _host.Tokens.LastUsedWrites.ShouldBe(2);
        _host.Tokens.LastUsedOf(token.Id).ShouldBe(_host.NowUtc);
    }

    [Test]
    public async Task After_twenty_failures_a_further_failure_is_429_and_a_valid_token_from_the_same_client_still_passes()
    {
        var (plainKey, _) = _host.Tokens.Add(_host.NowUtc);
        var unknown = Klacks.Distill.Api.Application.Mcp.McpTokenGenerator.Generate().PlainKey;
        for (var attempt = 0; attempt < McpDefaults.UnauthorizedFailuresPerWindow; attempt++)
        {
            (await PostAsync($"Bearer {unknown}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var throttled = await PostAsync($"Bearer {unknown}");
        var withoutToken = await PostAsync(authorization: null);
        var valid = await PostAsync($"Bearer {plainKey}");

        throttled.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        throttled.Headers.WwwAuthenticate.ShouldBeEmpty();
        withoutToken.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        valid.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        valid.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task The_failure_window_ends_after_a_minute()
    {
        for (var attempt = 0; attempt <= McpDefaults.UnauthorizedFailuresPerWindow; attempt++)
        {
            await PostAsync(authorization: null);
        }

        _host.Clock.Advance(TimeSpan.FromSeconds(McpDefaults.UnauthorizedWindowSeconds));

        await ShouldBeChallengedAsync(await PostAsync(authorization: null));
    }

    [Test]
    public async Task The_mcp_policy_accepts_only_the_token_scheme_and_the_fallback_only_the_cookie()
    {
        var policies = _host.Services.GetRequiredService<IAuthorizationPolicyProvider>();

        var mcp = (await policies.GetPolicyAsync(McpPolicies.Token)).ShouldNotBeNull();
        var fallback = (await policies.GetFallbackPolicyAsync()).ShouldNotBeNull();

        mcp.AuthenticationSchemes.ShouldBe([McpClaimTypes.Scheme]);
        fallback.AuthenticationSchemes.ShouldBe([CookieAuthenticationDefaults.AuthenticationScheme]);
    }

    [Test]
    public async Task No_log_line_carries_the_token_or_its_hash()
    {
        var (plainKey, token) = _host.Tokens.Add(_host.NowUtc);
        var unknown = Klacks.Distill.Api.Application.Mcp.McpTokenGenerator.Generate().PlainKey;

        await PostAsync($"Bearer {plainKey}");
        await PostAsync($"Bearer {unknown}");

        var text = string.Join('\n', _host.Logs.AllText);
        text.ShouldNotContain(plainKey);
        text.ShouldNotContain(unknown);
        text.ShouldNotContain(token.TokenHash);
        text.ShouldNotContain(plainKey[McpDefaults.TokenPrefix.Length..]);
    }

    private async Task<HttpResponseMessage> PostAsync(string? authorization)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = McpPipelineTestHost.JsonBody() };
        if (authorization is not null)
        {
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, authorization);
        }

        return await _host.Client.SendAsync(request);
    }

    private static async Task ShouldBeChallengedAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Select(value => value.ToString()).ShouldBe([McpRoutes.BearerChallenge]);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }
}
