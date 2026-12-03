// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Encodings.Web;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Constants;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// Signs in an MCP request by its personal token: exactly one <c>Authorization</c> header, scheme <c>Bearer</c> in any letter case,
/// then a well-formed <c>distill_mcp_…</c> string. The lookup always runs, so a valid token signs in also from an address whose failure
/// window is full (all local tools share one address); the throttle only decides between 401 and 429 for a failed attempt. The SHA-256 of the string is looked up through its unique index; only a token that is
/// neither revoked nor expired at this moment signs in, so a revocation takes effect on the next request. The hash is the secret that
/// is compared, so the lookup needs no constant-time comparison of the string. The last use is written at most once per
/// <see cref="McpDefaults.LastUsedWriteIntervalSeconds"/>. Every failure (no header, two headers, wrong shape, unknown, revoked or expired
/// token) gives the same answer: 401 with <c>WWW-Authenticate: Bearer</c> and an empty body, or 429 once the client's failure window is
/// full. The failure text is one fixed sentence, and neither the header nor the token nor its hash is ever logged.
/// </summary>
/// <param name="options">The scheme options</param>
/// <param name="logger">Logger factory of the framework handler</param>
/// <param name="encoder">URL encoder of the framework handler</param>
/// <param name="tokens">The token store of the request scope</param>
/// <param name="throttle">The counter of failed sign-ins per client address</param>
/// <param name="clock">Current time, for the expiry and the last use</param>
public sealed class DistillMcpTokenAuthenticationHandler(
    IOptionsMonitor<DistillMcpTokenSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IMcpTokenRepository tokens,
    IMcpUnauthorizedThrottle throttle,
    TimeProvider clock)
    : AuthenticationHandler<DistillMcpTokenSchemeOptions>(options, logger, encoder)
{
    public const string FailureMessage = "The MCP token is missing or not valid.";

    private const char Space = ' ';

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderNames.Authorization, out var values) || values.Count == 0)
        {
            return AuthenticateResult.NoResult();
        }

        if (values.Count != 1 || !TryReadToken(values[0], out var plainKey))
        {
            return AuthenticateResult.Fail(FailureMessage);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var token = await tokens.FindActiveByHashAsync(McpTokenGenerator.Hash(plainKey), now, Context.RequestAborted);
        if (token is null)
        {
            return AuthenticateResult.Fail(FailureMessage);
        }

        await tokens.TouchLastUsedAsync(
            token.Id, now, now.AddSeconds(-McpDefaults.LastUsedWriteIntervalSeconds), Context.RequestAborted);
        return AuthenticateResult.Success(new AuthenticationTicket(McpPrincipalReader.Create(token), McpClaimTypes.Scheme));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var clientKey = Context.Connection.RemoteIpAddress?.ToString() ?? McpDefaults.UnknownClientKey;
        if (throttle.RegisterFailure(clientKey))
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return Task.CompletedTask;
        }

        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers[HeaderNames.WWWAuthenticate] = McpRoutes.BearerChallenge;
        return Task.CompletedTask;
    }

    private static bool TryReadToken(string? headerValue, out string plainKey)
    {
        plainKey = string.Empty;
        var trimmed = headerValue?.Trim();
        var gap = trimmed?.IndexOf(Space) ?? -1;
        if (trimmed is null || gap <= 0
            || !string.Equals(trimmed[..gap], McpRoutes.BearerChallenge, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var candidate = trimmed[gap..].Trim();
        if (!McpTokenGenerator.IsWellFormed(candidate))
        {
            return false;
        }

        plainKey = candidate;
        return true;
    }
}
