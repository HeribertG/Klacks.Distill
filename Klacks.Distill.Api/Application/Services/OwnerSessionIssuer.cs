// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Opens a new server-side session after a successful sign-in: a new random id for every sign-in (no session fixation), the idle end
/// <see cref="OwnerSessionDefaults.IdleHours"/> hours and the absolute end <see cref="OwnerSessionDefaults.AbsoluteDays"/> days ahead, the
/// sign-in time as the base of the freshness rule. The row is added only while the password hash the sign-in was checked against is
/// still stored, so a sign-in that lost the race against a password change opens nothing. Times come from <see cref="TimeProvider"/>,
/// not from the installation clock, so the sign-in keeps working with a wrong time zone setting.
/// </summary>
/// <param name="sessions">Stores the new session</param>
/// <param name="time">The time of the sign-in</param>
public sealed class OwnerSessionIssuer(IOwnerSessionRepository sessions, TimeProvider time)
{
    /// <param name="verifiedPasswordHash">The stored hash the password was checked against</param>
    /// <param name="method">How the owner signed in</param>
    /// <param name="device">The device and address of the sign-in</param>
    /// <returns>The session id for the cookie, or null when no owner exists or the password changed meanwhile</returns>
    public async Task<string?> OpenAsync(
        string verifiedPasswordHash, OwnerAuthMethod method, SignInDevice device, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var token = OwnerSessionTokens.New();
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = token.Hash,
            AuthMethod = method,
            CreatedUtc = now,
            LastSeenUtc = now,
            AuthenticatedUtc = now,
            IdleExpiresUtc = now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = now.AddDays(OwnerSessionDefaults.AbsoluteDays),
            DevicePlatform = device.Platform,
            DeviceBrowser = device.Browser,
            CreatedIp = device.Ip,
        };

        return await sessions.AddAsync(session, verifiedPasswordHash, OwnerSessionDefaults.MaxActive, cancellationToken)
            ? token.PlainToken
            : null;
    }
}
