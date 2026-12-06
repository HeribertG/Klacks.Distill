// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The reminders of the recovery way (owner decision 2026-12-06): every change announced by a restricted session and every passkey added
/// there that still waits is reminded <see cref="RecoveryRestrictionDefaults.FirstReminderHours"/> hours after it was announced and
/// <see cref="RecoveryRestrictionDefaults.LastReminderHoursBefore"/> hours before its wait ends, as a row of the sign-in log with the
/// outcome <see cref="SignInEventOutcome.Reminder"/> and the end of the wait; the security alerts turn it into its own message. The
/// mark of a stage and its row are written in one transaction, only while the change still waits (conditional update), so two runs
/// never write it twice, a cancelled change is never reminded and a failed write leaves no mark: it is logged by its exception type and
/// tried again at the next run. When both are due at once (the service did not run), only the last one is written.
/// </summary>
/// <param name="pending">The waiting changes and passkeys</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="time">The current instant</param>
/// <param name="logger">Logs the count only</param>
public sealed class RecoveryReminderWriter(
    IPendingSecurityChangeRepository pending, SignInEventRecorder events, TimeProvider time, ILogger<RecoveryReminderWriter> logger)
{
    private static readonly SignInDevice NoDevice = new(DevicePlatform.Unknown, DeviceBrowser.Other, null);

    /// <returns>How many reminders were written</returns>
    public async Task<int> WriteDueAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var written = 0;
        foreach (var change in await pending.ListWaitingAsync(now, cancellationToken))
        {
            var stage = change.ReminderStageAt(now);
            if (stage > change.RemindersSent && await TryRemindAsync(change, stage, now, cancellationToken))
            {
                written++;
            }
        }

        if (written > 0)
        {
            logger.LogInformation("Reminders of the recovery way written ({Count})", written);
        }

        return written;
    }

    private async Task<bool> TryRemindAsync(PendingSecurityChange change, short stage, DateTime now, CancellationToken cancellationToken)
    {
        try
        {
            var row = events.Row(change.Kind, SignInEventOutcome.Reminder, null, NoDevice, null, change.EffectiveUtc);
            return await pending.RemindAsync(change.Id, stage, row, now, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("A reminder of the recovery way could not be written; it is tried again ({ExceptionType})", exception.GetType().Name);
            return false;
        }
    }
}
