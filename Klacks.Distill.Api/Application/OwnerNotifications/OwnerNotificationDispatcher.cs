// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Logging;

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
/// </summary>
/// <param name="settings">The owner's notification settings: switch, token, chat, language, link, channel state, dispatch times</param>
/// <param name="events">The event ledger with the reservation and its revert</param>
/// <param name="channel">The one way a message reaches the owner</param>
/// <param name="clock">The current instant and the installation's wall-clock time</param>
/// <param name="testGate">The cooldown of the test message</param>
/// <param name="logger">Receives the outcome of a dispatch by kind counts and outcome names only</param>
public sealed class OwnerNotificationDispatcher(
    IOwnerNotificationSettingsRepository settings,
    IOwnerNotificationEventRepository events,
    IOwnerNotificationChannel channel,
    IDistillClock clock,
    OwnerNotificationTestGate testGate,
    ILogger<OwnerNotificationDispatcher> logger)
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(OwnerNotificationRules.RetryMinutes);
    private static readonly TimeSpan RefusedDelay = TimeSpan.FromMinutes(OwnerNotificationRules.RefusedRetryMinutes);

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

        var text = OwnerNotificationTemplates.Render(CountsByKind(due), setting.Language, setting.LinkBaseUrl);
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

        var delivery = await channel.DeliverAsync(OwnerNotificationTemplates.RenderTest(setting.Language, setting.LinkBaseUrl), cancellationToken);
        logger.LogInformation("Owner notification test message ended ({Outcome})", delivery.Outcome);
        await SaveStateIfRejectedAsync(delivery.Outcome, setting.ProtectedBotToken!, setting.ChatId!.Value);
        return new SendTestNotificationResult(SendTestNotificationState.Sent, delivery.Outcome, null);
    }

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
