// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// Turns new rows of the sign-in log into security alerts of the event ledger (delivery L10). It reads the log, not the code that writes
/// it, so the reset on the server (written by a script straight into the database) is seen too. It looks back
/// <see cref="SecurityAlertRules.MaxAgeHours"/> hours only, takes the rows <see cref="SecurityAlertTriggers.IsAlert"/> names, and adds one
/// open alert, due at once, for each row that has none yet (the key holds the row's id, so an alert is never added twice). The alert
/// holds the key and the time of the row only; the dispatcher reads the closed facts of the row when it renders the message.
/// </summary>
/// <param name="signIns">Reads the sign-in log</param>
/// <param name="alerts">Names the log rows that already have an alert</param>
/// <param name="events">Adds the new alerts to the ledger</param>
/// <param name="clock">The current instant</param>
public sealed class SecurityAlertDetector(
    ISignInEventRepository signIns, ISecurityAlertRepository alerts, IOwnerNotificationEventRepository events, IDistillClock clock)
{
    /// <returns>How many alerts were added</returns>
    public async Task<int> DetectAsync(CancellationToken cancellationToken)
    {
        var sinceUtc = clock.UtcNow.AddHours(-SecurityAlertRules.MaxAgeHours);
        var rows = (await signIns.ListSinceAsync(sinceUtc, cancellationToken))
            .Where(row => SecurityAlertTriggers.IsAlert(row.Kind, row.Outcome))
            .ToList();
        if (rows.Count == 0)
        {
            return 0;
        }

        var known = await alerts.ListKeysSinceAsync(sinceUtc, cancellationToken);
        var created = rows
            .Select(row => (Row: row, Key: SecurityAlertKey.For(row)))
            .Where(entry => !known.Contains(entry.Key))
            .Select(entry => new OwnerNotificationEvent
            {
                Id = Guid.NewGuid(),
                Kind = OwnerNotificationKind.Security,
                SubjectKey = entry.Key,
                ConditionSinceUtc = entry.Row.OccurredUtc,
                DueUtc = entry.Row.OccurredUtc,
            })
            .ToList();
        if (created.Count > 0)
        {
            await events.AddAsync(created, cancellationToken);
        }

        return created.Count;
    }
}
