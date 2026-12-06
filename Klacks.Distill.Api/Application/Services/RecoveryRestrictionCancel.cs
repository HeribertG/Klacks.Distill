// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Ends the recovery way: every announced change is cancelled, the passkeys added in a restricted session and still in their wait are
/// removed and the restricted sessions are ended. It runs on every sign-in the restriction does not cover (a passkey out of its wait,
/// the password with the authenticator) and when an unrestricted session asks for it. Only a cancel that changed something is written
/// to the sign-in log (<see cref="SignInEventKind.PendingChangesCancelled"/>, no alert: the owner did it).
/// </summary>
/// <param name="pending">Cancels in one transaction</param>
/// <param name="time">The moment of the cancel</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the count only</param>
public sealed class RecoveryRestrictionCancel(
    IPendingSecurityChangeRepository pending, TimeProvider time, SignInEventRecorder events, ILogger<RecoveryRestrictionCancel> logger)
{
    /// <param name="method">How the session that cancels was opened</param>
    /// <param name="device">The device and address of the request, for the sign-in log</param>
    /// <param name="sessionId">The session that cancels</param>
    /// <returns>How many announcements, passkeys and sessions were ended</returns>
    public async Task<int> CancelAsync(OwnerAuthMethod method, SignInDevice device, Guid sessionId, CancellationToken cancellationToken)
    {
        var ended = await pending.CancelAllAsync(time.GetUtcNow().UtcDateTime, cancellationToken);
        if (ended > 0)
        {
            logger.LogWarning("Recovery way cancelled ({Count} rows)", ended);
            await events.RecordAsync(SignInEventKind.PendingChangesCancelled, SignInEventOutcome.Succeeded, method, device, sessionId);
        }

        return ended;
    }
}
