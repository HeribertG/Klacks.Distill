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
/// sign-in time as the base of the freshness rule (for a passkey sign-in also of the passkey-only freshness), and the recovery
/// restriction, fixed for the life of the session. The row is added only while the password hash the sign-in was checked against is
/// still stored, so a sign-in that lost the race against a password change opens nothing. A sign-in that came with a still valid cookie
/// ends that cookie's session in the same step, so signing in again from the same browser takes no second slot. All times are UTC from
/// <see cref="TimeProvider"/>; no company time zone is involved.
/// </summary>
/// <param name="sessions">Stores the new session</param>
/// <param name="time">The time of the sign-in</param>
public sealed class OwnerSessionIssuer(IOwnerSessionRepository sessions, TimeProvider time)
{
    /// <param name="verifiedPasswordHash">The stored hash the password was checked against</param>
    /// <param name="method">How the owner signed in</param>
    /// <param name="device">The device and address of the sign-in</param>
    /// <param name="replacedSessionId">The session of the cookie the sign-in came with; null without a valid cookie</param>
    /// <param name="recoveryRestricted">True for a sign-in on the recovery way (recovery code, or a passkey still in its wait)</param>
    /// <returns>The row id and the session id for the cookie, or null when no owner exists or the password changed meanwhile</returns>
    public async Task<OpenedOwnerSession?> OpenAsync(
        string verifiedPasswordHash,
        OwnerAuthMethod method,
        SignInDevice device,
        Guid? replacedSessionId,
        bool recoveryRestricted,
        CancellationToken cancellationToken)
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
            PasskeyVerifiedUtc = method == OwnerAuthMethod.Passkey ? now : null,
            RecoveryRestricted = recoveryRestricted,
            IdleExpiresUtc = now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = now.AddDays(OwnerSessionDefaults.AbsoluteDays),
            DevicePlatform = device.Platform,
            DeviceBrowser = device.Browser,
            CreatedIp = device.Ip,
        };

        return await sessions.AddAsync(session, verifiedPasswordHash, OwnerSessionDefaults.MaxActive, replacedSessionId, cancellationToken)
            ? new OpenedOwnerSession(session.Id, token.PlainToken)
            : null;
    }
}
