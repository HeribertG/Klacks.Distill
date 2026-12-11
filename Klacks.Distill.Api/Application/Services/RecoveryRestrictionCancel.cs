// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Ends the recovery way: every announced change is cancelled, the passkeys added in a restricted session and still in their wait are
/// removed and the restricted sessions are ended. It runs on every sign-in the restriction does not cover (a passkey out of its wait,
/// the password with the authenticator), when an unrestricted session asks for it, and on the anonymous cancel with a code of the
/// authenticator app. A sign-in that cancels leaves its session a notice of what it cancelled (F47). A cancel is written to the sign-in log (<see cref="SignInEventKind.PendingChangesCancelled"/>, a security alert of
/// the recovery way) when it changed something, and always for the anonymous cancel.
/// </summary>
/// <param name="pending">Cancels in one transaction</param>
/// <param name="time">The moment of the cancel</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the count only</param>
public sealed class RecoveryRestrictionCancel(
    IPendingSecurityChangeRepository pending, TimeProvider time, SignInEventRecorder events, ILogger<RecoveryRestrictionCancel> logger)
{
    /// <param name="method">How the session that cancels was opened; null for the anonymous cancel</param>
    /// <param name="device">The device and address of the request, for the sign-in log</param>
    /// <param name="sessionId">The session that cancels; null for the anonymous cancel</param>
    /// <param name="alwaysLogged">Writes the log row also when nothing was there to cancel</param>
    /// <param name="leavesNotice">The session keeps a notice of what was cancelled until the owner confirms it (a sign-in that cancels;
    /// not a cancel the owner asked for himself); without a session there is none</param>
    /// <returns>How many announcements, passkeys and sessions were ended</returns>
    public async Task<int> CancelAsync(
        OwnerAuthMethod? method,
        SignInDevice device,
        Guid? sessionId,
        CancellationToken cancellationToken,
        bool alwaysLogged = false,
        bool leavesNotice = true)
    {
        var ended = await pending.CancelAllAsync(time.GetUtcNow().UtcDateTime, leavesNotice ? sessionId : null, cancellationToken);
        if (ended > 0 || alwaysLogged)
        {
            logger.LogWarning("Recovery way cancelled ({Count} rows)", ended);
            await events.RecordAsync(SignInEventKind.PendingChangesCancelled, SignInEventOutcome.Succeeded, method, device, sessionId);
        }

        return ended;
    }
}
