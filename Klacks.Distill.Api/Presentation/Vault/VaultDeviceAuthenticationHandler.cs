// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Domain.Constants;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Vault;

/// <summary>
/// Signs in a request of the vault extension by its device token: exactly one <c>Authorization</c> header, scheme <c>Bearer</c> in any
/// letter case, then a well-formed <c>distill_vault_…</c> string whose SHA-256 belongs to a device that is not revoked. A request that
/// carries an <c>Origin</c> header must carry exactly one, equal to the extension origin the device was paired from (a request without
/// one passes this rule). A revocation takes effect on the next request. The last use is written at most once per
/// <see cref="VaultDefaults.LastUsedWriteIntervalSeconds"/>. A failure of these checks answers 401 with <c>WWW-Authenticate: Bearer</c>
/// and an empty body, and nothing else does: the extension drops its pairing on any 401, so a fault of the device store is never turned
/// into a failed sign-in; it leaves this handler as the exception it is and becomes a server error. Neither the header, the token nor
/// its hash is ever logged.
/// </summary>
/// <param name="options">The scheme options</param>
/// <param name="logger">Logger factory of the framework handler</param>
/// <param name="encoder">URL encoder of the framework handler</param>
/// <param name="devices">The paired devices</param>
/// <param name="clock">Current time, for the last use</param>
public sealed class VaultDeviceAuthenticationHandler(
    IOptionsMonitor<VaultDeviceSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IVaultDeviceRepository devices,
    TimeProvider clock)
    : AuthenticationHandler<VaultDeviceSchemeOptions>(options, logger, encoder)
{
    public const string FailureMessage = "The vault device token is missing or not valid.";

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

        var device = await devices.FindActiveByHashAsync(VaultSecretGenerator.Hash(plainKey), Context.RequestAborted);
        if (device is null || !OriginMatches(device.Origin))
        {
            return AuthenticateResult.Fail(FailureMessage);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        await devices.TouchLastUsedAsync(
            device.Id, now, now.AddSeconds(-VaultDefaults.LastUsedWriteIntervalSeconds), Context.RequestAborted);
        var identity = new ClaimsIdentity(
            [new Claim(VaultClaimTypes.DeviceId, device.Id.ToString(VaultDefaults.DeviceIdGuidFormat, CultureInfo.InvariantCulture))],
            VaultClaimTypes.Scheme);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), VaultClaimTypes.Scheme));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers[HeaderNames.WWWAuthenticate] = VaultRoutes.BearerScheme;
        return Task.CompletedTask;
    }

    private bool OriginMatches(string boundOrigin) =>
        !Request.Headers.TryGetValue(HeaderNames.Origin, out var origins)
        || origins.Count == 0
        || (origins.Count == 1 && string.Equals(origins[0], boundOrigin, StringComparison.Ordinal));

    private static bool TryReadToken(string? headerValue, out string plainKey)
    {
        plainKey = string.Empty;
        var trimmed = headerValue?.Trim();
        var gap = trimmed?.IndexOf(Space) ?? -1;
        if (trimmed is null || gap <= 0 || !string.Equals(trimmed[..gap], VaultRoutes.BearerScheme, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var candidate = trimmed[gap..].Trim();
        if (!VaultSecretGenerator.IsWellFormedToken(candidate))
        {
            return false;
        }

        plainKey = candidate;
        return true;
    }
}
