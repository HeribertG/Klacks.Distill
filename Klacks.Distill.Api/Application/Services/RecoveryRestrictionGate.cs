// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The wait of the recovery way (security review 2026-12-06): a protected change (password, passkey removal, authenticator replacement or
/// removal, new recovery codes) asked for in a restricted session is not done but announced, and may be done from such a session once
/// <see cref="Domain.Constants.RecoveryRestrictionDefaults.WaitHours"/> hours have passed. The caller checks its own input first, so a
/// refused request announces nothing. A new announcement is written to the sign-in log with the outcome
/// <see cref="SignInEventOutcome.Announced"/>, which raises its own security alert; asking again while it waits changes nothing. A
/// released announcement is used once. A session that is not restricted passes at once. A session that ended while its request was on
/// its way (a cancel revoked it) gets the same answer, but nothing is written; its next request is signed out.
/// </summary>
/// <param name="pending">The announcements</param>
/// <param name="time">The moment of the request</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the kind only</param>
public sealed class RecoveryRestrictionGate(
    IPendingSecurityChangeRepository pending, TimeProvider time, SignInEventRecorder events, ILogger<RecoveryRestrictionGate> logger)
{
    /// <summary>Passes a released change and uses its announcement up; otherwise announces it.</summary>
    /// <param name="request">The change</param>
    /// <returns>Null when the change may be done now; otherwise from when it may be done</returns>
    public Task<DateTime?> PassOrAnnounceAsync(RestrictedChangeRequest request, CancellationToken cancellationToken) =>
        CheckAsync(request, true, cancellationToken);

    /// <summary>Like <see cref="PassOrAnnounceAsync"/>, but a released announcement stays, for a change done in two steps whose second
    /// step uses it up (the authenticator set-up), or whose own last check comes after the gate (<see cref="UseUpAsync"/>).</summary>
    /// <param name="request">The change</param>
    /// <returns>Null when the change may be started now; otherwise from when it may be done</returns>
    public Task<DateTime?> PeekOrAnnounceAsync(RestrictedChangeRequest request, CancellationToken cancellationToken) =>
        CheckAsync(request, false, cancellationToken);

    /// <summary>Uses up the released announcement a <see cref="PeekOrAnnounceAsync"/> passed, right before the change.</summary>
    /// <param name="request">The change</param>
    /// <returns>True when the change may be done (a session that is not restricted, or a released announcement used now); false when it
    /// was cancelled meanwhile</returns>
    public async Task<bool> UseUpAsync(RestrictedChangeRequest request, CancellationToken cancellationToken) =>
        !request.RecoveryRestricted
        || await pending.ConsumeAsync(request.Kind, request.TargetId, time.GetUtcNow().UtcDateTime, cancellationToken);

    private async Task<DateTime?> CheckAsync(RestrictedChangeRequest request, bool useUp, CancellationToken cancellationToken)
    {
        if (!request.RecoveryRestricted)
        {
            return null;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var released = useUp
            ? await pending.ConsumeAsync(request.Kind, request.TargetId, now, cancellationToken)
            : await pending.IsReleasedAsync(request.Kind, request.TargetId, now, cancellationToken);
        if (released)
        {
            logger.LogInformation("Announced change released ({Kind})", request.Kind);
            return null;
        }

        var announced = await pending.AnnounceAsync(request.Kind, request.TargetId, request.SessionId, now, cancellationToken);
        if (announced is null)
        {
            logger.LogWarning("Change of a restricted session not announced: the session ended meanwhile ({Kind})", request.Kind);
            return now.AddHours(RecoveryRestrictionDefaults.WaitHours);
        }

        if (announced.Created)
        {
            logger.LogWarning("Change of a restricted session announced ({Kind})", request.Kind);
            await events.RecordAsync(
                request.Kind, SignInEventOutcome.Announced, request.Method, request.Device, request.SessionId, announced.EffectiveUtc);
        }

        return announced.EffectiveUtc;
    }
}
