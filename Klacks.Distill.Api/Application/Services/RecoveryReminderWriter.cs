// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The reminders of the recovery way (owner decision 2026-12-06): every change announced by a restricted session and every passkey added
/// there that still waits is reminded <see cref="RecoveryRestrictionDefaults.FirstReminderHours"/> hours after it was announced and
/// <see cref="RecoveryRestrictionDefaults.LastReminderHoursBefore"/> hours before its wait ends, as a row of the sign-in log with the
/// outcome <see cref="SignInEventOutcome.Reminder"/> and the end of the wait; the security alerts turn it into its own message. A
/// reminder is marked before its row is written (conditional update), so two runs never write it twice; when both are due at once
/// (the service did not run), only the last one is written. A cancelled change has no row any more and is never reminded.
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
            if (stage <= change.RemindersSent || !await pending.MarkRemindedAsync(change.Id, stage, cancellationToken))
            {
                continue;
            }

            await events.RecordAsync(change.Kind, SignInEventOutcome.Reminder, null, NoDevice, null, change.EffectiveUtc);
            written++;
        }

        if (written > 0)
        {
            logger.LogInformation("Reminders of the recovery way written ({Count})", written);
        }

        return written;
    }
}
