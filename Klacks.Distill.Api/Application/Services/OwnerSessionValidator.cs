// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Checks the session id of a request cookie against the server-side sessions on every request: the session must exist (by the
/// SHA-256 of the id), be unrevoked, used within the idle time and younger than the absolute limit. A valid session slides its idle end
/// to <see cref="OwnerSessionDefaults.IdleHours"/> hours after this request; the row is written at most once per
/// <see cref="OwnerSessionDefaults.TouchIntervalSeconds"/> seconds. A revocation therefore takes effect on the next request. Times come
/// from <see cref="TimeProvider"/>, not from the installation clock.
/// </summary>
/// <param name="sessions">Finds and touches the session</param>
/// <param name="time">The moment of the request</param>
public sealed class OwnerSessionValidator(IOwnerSessionRepository sessions, TimeProvider time)
{
    /// <param name="plainToken">The <c>distill:sid</c> claim of the cookie, or null when the cookie carries none (an old cookie)</param>
    /// <returns>The session, or null when the request has no valid session</returns>
    public async Task<ValidatedOwnerSession?> ValidateAsync(string? plainToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(plainToken))
        {
            return null;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var session = await sessions.FindActiveByHashAsync(OwnerSessionTokens.Hash(plainToken), now, cancellationToken);
        if (session is null)
        {
            return null;
        }

        await sessions.TouchAsync(
            session.Id,
            now,
            now.AddHours(OwnerSessionDefaults.IdleHours),
            now.AddSeconds(-OwnerSessionDefaults.TouchIntervalSeconds),
            cancellationToken);
        return new ValidatedOwnerSession(
            session.Id, session.AuthenticatedUtc, session.AuthMethod, session.PasskeyVerifiedUtc, session.RecoveryRestricted);
    }
}
