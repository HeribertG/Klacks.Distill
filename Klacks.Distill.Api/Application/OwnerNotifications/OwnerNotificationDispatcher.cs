// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// Sends the due notifications to the owner, at most once. Which kinds wait for the schedule is decided by
/// <see cref="OwnerNotificationKindRules.FollowsSchedule"/> inside the reservation (the store claims only those kinds). A dispatch goes on only while Telegram is on, the channel is ready and a
/// token and a chat are stored, and only when the schedule allows a message (no quiet hours, the cap since the last message, the
/// retry time). It then reserves the due, unreported rows (they become reported and the last-sent time moves on, in one step that
/// re-checks the cap) and delivers one message. The message is rendered from the counts of the due rows before anything is reserved, so a message
/// that cannot be built reserves nothing and its exception goes to the caller. A delivered or ambiguous message keeps the reservation
/// (a duplicate is worse than a missed message the Ui list still shows). A message that certainly did not leave is made due again
/// and tried after the retry wait (ten minutes, or the flood wait of the service when it is longer, at most an hour). A refused one
/// is made due again and tried after an hour. A rejected token or chat is made due again too and the channel state is saved against
/// the token and chat the delivery used, which stops all further attempts until the owner fixes it; a token or chat the owner
/// replaced meanwhile keeps its fresh state and waits ten minutes. A cancellation after the reservation (tick limit, shutdown) keeps the reservation like an
/// ambiguous message, and so does any other exception out of the delivery (nothing is reverted, the exception goes to the caller);
/// every write after the reservation ignores the cancellation, so no revert is left half done. The test message
/// goes through the same delivery but ignores the schedule, touches no row and no dispatch time, and is limited by its cooldown
/// (it answers not ready, or cooldown with the seconds to wait, without sending anything).
/// Security alerts (delivery L10) go first and apart from the schedule: no quiet hours, no cap, and the last-sent and next-attempt times
/// stay untouched. They need a recipient (<see cref="OwnerNotificationReadiness.CanCarrySecurityAlert"/>: in the internet mode the
/// switch cannot silence them); without one they stay open and go when a recipient is paired again (alerts older than
/// <see cref="SecurityAlertRules.MaxAgeHours"/> hours then go together in one summary, except the alerts of the recovery way, which
/// always go one by one). An alert whose log row is gone is dropped.
/// Locks and the other alerts have a limit each per <see cref="SecurityAlertRules.WindowMinutes"/> minutes, counted in messages from the
/// ledger (so a restart does not reset it; each message has its own claim time); each alert is its own message, and the last message a
/// limit allows sums up every alert of its group that waits. An alert is claimed (reported and resolved) before its delivery: a
/// delivered or ambiguous message keeps the claim, one that certainly did not leave is released and tried after
/// <see cref="SecurityAlertRules.RetryMinutes"/> minutes (or the longer flood wait of the service, at most an hour), a refused one after an
/// hour, a rejected token or chat right away once the channel is fixed (the channel state is saved), and a cancellation during the
/// delivery releases the claim before it goes on (a duplicate alert is better than a lost one). An open alert older than the retention of
/// the sign-in log is resolved even without a recipient. Right before the recipient changes, <see cref="WarnBeforeRecipientChangeAsync"/>
/// sends the change and every open alert apart from the limits and the due time.
/// </summary>
/// <param name="settings">The owner's notification settings: switch, token, chat, language, channel state, dispatch times</param>
/// <param name="events">The event ledger with the reservation and its revert</param>
/// <param name="alerts">The claim, release and count of the security alerts</param>
/// <param name="signIns">The rows of the sign-in log a security alert names</param>
/// <param name="deployment">Whether the installation runs in the internet mode, and the address the links of a message use</param>
/// <param name="channel">The one way a message reaches the owner</param>
/// <param name="clock">The current instant and the installation's wall-clock time</param>
/// <param name="time">Waits before the one retry of a recipient-change alert</param>
/// <param name="testGate">The cooldown of the test message</param>
/// <param name="logger">Receives the outcome of a dispatch by kind counts and outcome names only</param>
public sealed class OwnerNotificationDispatcher(
    IOwnerNotificationSettingsRepository settings,
    IOwnerNotificationEventRepository events,
    ISecurityAlertRepository alerts,
    ISignInEventRepository signIns,
    IOptions<DeploymentOptions> deployment,
    IOwnerNotificationChannel channel,
    IDistillClock clock,
    TimeProvider time,
    OwnerNotificationTestGate testGate,
    ILogger<OwnerNotificationDispatcher> logger)
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(OwnerNotificationRules.RetryMinutes);
    private static readonly TimeSpan RefusedDelay = TimeSpan.FromMinutes(OwnerNotificationRules.RefusedRetryMinutes);
    private static readonly TimeSpan SecurityRetryDelay = TimeSpan.FromMinutes(SecurityAlertRules.RetryMinutes);
    private static readonly TimeSpan SecurityWindow = TimeSpan.FromMinutes(SecurityAlertRules.WindowMinutes);
    private static readonly TimeSpan MaxRecipientRetryWait = TimeSpan.FromSeconds(SecurityAlertRules.MaxRecipientRetryWaitSeconds);

    private DateTime _lastClaimUtc = DateTime.MinValue;

    public async Task DispatchAsync(CancellationToken cancellationToken)
    {
        var setting = await settings.GetAsync(cancellationToken);
        if (!OwnerNotificationReadiness.IsReady(setting))
        {
            return;
        }

        var nowUtc = clock.UtcNow;
        if (!OwnerNotificationSchedule.MaySend(
                TimeOnly.FromDateTime(clock.LocalNow),
                nowUtc,
                setting.LastSentUtc,
                setting.NextAttemptUtc,
                OwnerNotificationRules.QuietStartHour,
                OwnerNotificationRules.QuietEndHour,
                OwnerNotificationRules.MinHoursBetweenMessages))
        {
            return;
        }

        var due = (await events.ListOpenAsync(cancellationToken)).Where(row => IsDue(row, nowUtc)).ToList();
        if (due.Count == 0)
        {
            return;
        }

        var text = OwnerNotificationTemplates.Render(CountsByKind(due), setting.Language, EffectiveLinkBaseUrl.Of(deployment.Value));
        var reservation = await events.ReserveDueAsync(nowUtc, OwnerNotificationRules.MinHoursBetweenMessages, cancellationToken);
        if (reservation.Rows.Count == 0)
        {
            return;
        }

        var delivery = await channel.DeliverAsync(text, cancellationToken);
        logger.LogInformation(
            "Owner notification dispatch ended ({Outcome}, {Rows} rows, {Kinds} kinds)",
            delivery.Outcome,
            reservation.Rows.Count,
            reservation.Rows.Select(row => row.Kind).Distinct().Count());
        await ApplyOutcomeAsync(reservation, delivery, setting.ProtectedBotToken!, setting.ChatId!.Value);
    }

    /// <returns>Sent with the outcome of the delivery, not ready (nothing sent), or cooldown with the seconds until the next test message may go</returns>
    public async Task<SendTestNotificationResult> SendTestAsync(CancellationToken cancellationToken)
    {
        var setting = await settings.GetAsync(cancellationToken);
        if (!OwnerNotificationReadiness.IsReady(setting))
        {
            return new SendTestNotificationResult(SendTestNotificationState.NotReady, null, null);
        }

        if (!testGate.TryEnter())
        {
            var wait = (int)Math.Ceiling(testGate.RemainingCooldown().TotalSeconds);
            return new SendTestNotificationResult(SendTestNotificationState.Cooldown, null, Math.Max(wait, 1));
        }

        var delivery = await channel.DeliverAsync(OwnerNotificationTemplates.RenderTest(setting.Language, EffectiveLinkBaseUrl.Of(deployment.Value)), cancellationToken);
        logger.LogInformation("Owner notification test message ended ({Outcome})", delivery.Outcome);
        await SaveStateIfRejectedAsync(delivery.Outcome, setting.ProtectedBotToken!, setting.ChatId!.Value);
        return new SendTestNotificationResult(SendTestNotificationState.Sent, delivery.Outcome, null);
    }

    /// <summary>
    /// Sends the due security alerts at once (see the class summary). Without a recipient nothing is sent and nothing is dropped: the
    /// alerts stay open and go when a recipient is paired again, several alerts older than the age limit then together in one summary.
    /// </summary>
    public async Task DispatchSecurityAsync(CancellationToken cancellationToken)
    {
        var nowUtc = clock.UtcNow;
        var open = (await events.ListOpenAsync(cancellationToken)).Where(row => OwnerNotificationKindRules.IsSecurityAlert(row.Kind)).ToList();
        var expiredUtc = nowUtc.AddDays(-SignInEventDefaults.RetentionDays);
        var expired = open.Where(row => row.ConditionSinceUtc < expiredUtc).Select(row => row.Id).ToList();
        if (expired.Count > 0)
        {
            await events.ResolveAsync(expired, nowUtc, cancellationToken);
        }

        var setting = await settings.GetAsync(cancellationToken);
        if (!OwnerNotificationReadiness.CanCarrySecurityAlert(setting, deployment.Value.IsInternet))
        {
            return;
        }

        var due = open
            .Where(row => row.ConditionSinceUtc >= expiredUtc && row.ReportedUtc is null && row.DueUtc <= nowUtc)
            .ToList();
        if (due.Count == 0)
        {
            return;
        }

        var oldestUtc = nowUtc.AddHours(-SecurityAlertRules.MaxAgeHours);
        var stale = due.Where(row => row.ConditionSinceUtc < oldestUtc).Select(row => row.Id).ToHashSet();
        var rowsById = (await signIns.ListByIdsAsync(due.Select(LogRowId).ToList(), cancellationToken)).ToDictionary(row => row.Id);
        var missing = due.Where(row => !rowsById.ContainsKey(LogRowId(row))).Select(row => row.Id).ToHashSet();
        if (missing.Count > 0)
        {
            await events.ResolveAsync(missing.ToList(), nowUtc, cancellationToken);
        }

        var sendable = due.Where(row => !missing.Contains(row.Id)).ToList();
        foreach (var group in sendable.GroupBy(row => SecurityAlertKey.GroupOf(row.SubjectKey)))
        {
            var left = SecurityAlertKey.LimitOf(group.Key)
                - await alerts.CountReportedSinceAsync(group.Key, nowUtc - SecurityWindow, cancellationToken);
            var pending = group.OrderBy(row => row.ConditionSinceUtc).ThenBy(row => row.Id).ToList();
            while (pending.Count > 0 && left > 0)
            {
                var staleWaiting = group.Key == SecurityAlertKey.AnnouncePrefix ? [] : pending.Where(row => stale.Contains(row.Id)).ToList();
                var batch = left == 1 && pending.Count > 1
                    ? pending.ToList()
                    : staleWaiting.Count > 1 ? staleWaiting : [pending[0]];
                if (!Continues((await SendSecurityAsync(batch, rowsById, setting, cancellationToken)).Outcome))
                {
                    return;
                }

                var sent = batch.Select(row => row.Id).ToHashSet();
                pending.RemoveAll(row => sent.Contains(row.Id));
                left--;
            }
        }
    }

    /// <summary>
    /// Tells the recipient still stored, right before its bot or chat is replaced or removed (or, in the local mode, the switch is turned
    /// off), about the change and every alert still open: apart from the flood limit and from the due time (an alert released into the
    /// future goes too), but at most <see cref="SecurityAlertRules.MaxRecipientAlertsPerWindow"/> recipient-change messages per window
    /// (counted apart from the other changes; above that the change alerts wait for the normal dispatch and its limits, while the other
    /// open alerts still go to the old recipient; older open recipient changes are never mixed into the summary). The change itself goes
    /// first as its own message and, after a failure that certainly did not leave, is tried once more (after the flood wait the service
    /// names, when it is at most <see cref="SecurityAlertRules.MaxRecipientRetryWaitSeconds"/> seconds and fits the budget; a refused
    /// message is not retried); the rest follows as one message (one alert in full, several as one summary), so the chat's rate limit is not hit.
    /// When the change row was not detected (a failed detection), the open alerts still go.
    /// </summary>
    /// <returns>Whether the change message was delivered (or possibly delivered)</returns>
    /// <param name="deadline">The end of the time budget of the warning; a retry that would end later is not made</param>
    public async Task<bool> WarnBeforeRecipientChangeAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var setting = await settings.GetAsync(cancellationToken);
        if (!OwnerNotificationReadiness.HasRecipient(setting))
        {
            return false;
        }

        var sentRecently = await alerts.CountReportedSinceAsync(SecurityAlertKey.RecipientPrefix, clock.UtcNow - SecurityWindow, cancellationToken);
        var capped = sentRecently >= SecurityAlertRules.MaxRecipientAlertsPerWindow;

        var waiting = (await events.ListOpenAsync(cancellationToken))
            .Where(row => OwnerNotificationKindRules.IsSecurityAlert(row.Kind) && row.ReportedUtc is null)
            .ToList();
        var rowsById = (await signIns.ListByIdsAsync(waiting.Select(LogRowId).ToList(), cancellationToken)).ToDictionary(row => row.Id);
        var known = waiting.Where(row => rowsById.ContainsKey(LogRowId(row))).OrderBy(row => row.ConditionSinceUtc).ThenBy(row => row.Id).ToList();
        var change = capped ? null : known.LastOrDefault(row => SecurityAlertTriggers.IsRecipientChange(rowsById[LogRowId(row)].Kind));
        var told = false;
        if (change is not null)
        {
            var delivery = await SendSecurityAsync([change], rowsById, setting, cancellationToken);
            if (delivery.Outcome == OwnerNotificationDeliveryOutcome.NotSent
                && TimeSpan.FromSeconds(delivery.RetryAfterSeconds ?? 0) is var wait
                && wait <= MaxRecipientRetryWait
                && time.GetUtcNow() + wait < deadline)
            {
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, time, cancellationToken);
                }

                delivery = await SendSecurityAsync([change], rowsById, setting, cancellationToken);
            }

            if (!Continues(delivery.Outcome))
            {
                return false;
            }

            told = true;
        }

        var rest = known.Where(row => !SecurityAlertTriggers.IsRecipientChange(rowsById[LogRowId(row)].Kind)).ToList();
        if (rest.Count > 0)
        {
            await SendSecurityAsync(rest, rowsById, setting, cancellationToken);
        }

        return told;
    }

    private async Task<OwnerNotificationDelivery> SendSecurityAsync(
        List<OwnerNotificationEvent> batch,
        IReadOnlyDictionary<Guid, SignInEvent> rowsById,
        OwnerNotificationSetting setting,
        CancellationToken cancellationToken)
    {
        var text = batch.Count > 1
            ? OwnerNotificationTemplates.RenderSecuritySummary(batch.Count, setting.Language)
            : OwnerNotificationTemplates.RenderSecurity(
                Facts(rowsById[LogRowId(batch[0])]), setting.Language, EffectiveLinkBaseUrl.Of(deployment.Value));
        var ids = batch.Select(row => row.Id).ToList();
        if (await alerts.ClaimAsync(ids, NextClaimUtc(), cancellationToken) == 0)
        {
            return new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null);
        }

        OwnerNotificationDelivery delivery;
        try
        {
            delivery = await channel.DeliverAsync(text, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await alerts.ReleaseAsync(ids, clock.UtcNow, CancellationToken.None);
            throw;
        }

        logger.LogInformation("Owner security alert ended ({Outcome}, {Rows} rows)", delivery.Outcome, ids.Count);
        switch (delivery.Outcome)
        {
            case OwnerNotificationDeliveryOutcome.NotSent:
                var floodWait = TimeSpan.FromSeconds(Math.Min(delivery.RetryAfterSeconds ?? 0, OwnerNotificationRules.MaxRetryAfterSeconds));
                await alerts.ReleaseAsync(
                    ids, clock.UtcNow + (floodWait > SecurityRetryDelay ? floodWait : SecurityRetryDelay), CancellationToken.None);
                break;
            case OwnerNotificationDeliveryOutcome.Refused:
                await alerts.ReleaseAsync(ids, clock.UtcNow + RefusedDelay, CancellationToken.None);
                break;
            case OwnerNotificationDeliveryOutcome.TokenRejected:
            case OwnerNotificationDeliveryOutcome.RecipientUnreachable:
                await alerts.ReleaseAsync(ids, clock.UtcNow, CancellationToken.None);
                await SaveStateIfRejectedAsync(delivery.Outcome, setting.ProtectedBotToken!, setting.ChatId!.Value);
                break;
        }

        return delivery;
    }

    private static bool Continues(OwnerNotificationDeliveryOutcome outcome) =>
        outcome is OwnerNotificationDeliveryOutcome.Delivered or OwnerNotificationDeliveryOutcome.Ambiguous;

    private DateTime NextClaimUtc()
    {
        var nowUtc = clock.UtcNow;
        nowUtc = new DateTime(nowUtc.Ticks - (nowUtc.Ticks % TimeSpan.TicksPerMicrosecond), DateTimeKind.Utc);
        _lastClaimUtc = nowUtc > _lastClaimUtc ? nowUtc : _lastClaimUtc.AddMicroseconds(1);
        return _lastClaimUtc;
    }

    private SecurityAlertFacts Facts(SignInEvent row) =>
        new(
            row.Kind,
            row.Method,
            row.DevicePlatform,
            row.DeviceBrowser,
            row.Ip,
            TimeOnly.FromDateTime(clock.GetLocalTime(row.OccurredUtc)),
            row.Outcome is SignInEventOutcome.Announced or SignInEventOutcome.Reminder
                ? clock.GetLocalTime(row.EffectiveUtc ?? row.OccurredUtc.AddHours(RecoveryRestrictionDefaults.WaitHours))
                : null,
            row.Outcome == SignInEventOutcome.Reminder);

    private static Guid LogRowId(OwnerNotificationEvent row) => SecurityAlertKey.TryReadId(row.SubjectKey, out var id) ? id : Guid.Empty;

    private static bool IsDue(OwnerNotificationEvent row, DateTime nowUtc) =>
        row.ReportedUtc is null && row.DueUtc <= nowUtc && OwnerNotificationKindRules.FollowsSchedule(row.Kind);

    private static Dictionary<OwnerNotificationKind, int> CountsByKind(IReadOnlyList<OwnerNotificationEvent> rows) =>
        rows.GroupBy(row => row.Kind).ToDictionary(group => group.Key, group => group.Count());

    private async Task ApplyOutcomeAsync(
        OwnerNotificationReservation reservation, OwnerNotificationDelivery delivery, string usedProtectedBotToken, long usedChatId)
    {
        switch (delivery.Outcome)
        {
            case OwnerNotificationDeliveryOutcome.NotSent:
                var wait = TimeSpan.FromSeconds(Math.Min(delivery.RetryAfterSeconds ?? 0, OwnerNotificationRules.MaxRetryAfterSeconds));
                await events.RevertReservationAsync(reservation, clock.UtcNow + (wait > RetryDelay ? wait : RetryDelay), CancellationToken.None);
                break;
            case OwnerNotificationDeliveryOutcome.Refused:
                await events.RevertReservationAsync(reservation, clock.UtcNow + RefusedDelay, CancellationToken.None);
                break;
            case OwnerNotificationDeliveryOutcome.TokenRejected:
            case OwnerNotificationDeliveryOutcome.RecipientUnreachable:
                await events.RevertReservationAsync(reservation, null, CancellationToken.None);
                if (!await SaveStateIfRejectedAsync(delivery.Outcome, usedProtectedBotToken, usedChatId))
                {
                    await events.SaveNextAttemptAsync(clock.UtcNow + RetryDelay, CancellationToken.None);
                }

                break;
        }
    }

    private async Task<bool> SaveStateIfRejectedAsync(OwnerNotificationDeliveryOutcome outcome, string usedProtectedBotToken, long usedChatId)
    {
        var state = outcome switch
        {
            OwnerNotificationDeliveryOutcome.TokenRejected => OwnerNotificationChannelState.TokenRejected,
            OwnerNotificationDeliveryOutcome.RecipientUnreachable => OwnerNotificationChannelState.RecipientUnreachable,
            _ => (OwnerNotificationChannelState?)null,
        };
        return state is { } rejected && await settings.SaveChannelStateAsync(rejected, usedProtectedBotToken, usedChatId, CancellationToken.None);
    }
}
