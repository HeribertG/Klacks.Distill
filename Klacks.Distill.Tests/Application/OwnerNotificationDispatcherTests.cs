// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Time;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The dispatch of the notification messages against the state machine of the plan: quiet hours and the bundle at seven, the
/// two-hour cap that survives a restart, a reservation before the delivery and what each outcome does to it (a message that may have
/// arrived is never sent again, one that certainly did not is retried later, a rejected token or chat stops everything), the test
/// message that ignores the schedule but not its cooldown, and writes that survive a cancelled tick. The clock is a manual one in the
/// Europe/Zurich zone (winter time, UTC+1), the repositories and the channel are in-memory stand-ins.
/// </summary>
[TestFixture]
public class OwnerNotificationDispatcherTests
{
    private const string ZurichZone = "Europe/Zurich";
    private const string Token = "protected-token-blob";
    private const string OtherToken = "another-protected-token-blob";
    private const long OtherChatId = 5550001112;
    private const long ChatId = 4711004711;
    private const int ZurichOffsetHours = 1;
    private const int RetryMinutes = 10;
    private const int RefusedRetryMinutes = 60;
    private const int CapHours = 2;
    private const int CooldownSeconds = 60;
    private const int MaxRetryAfterSeconds = 3600;

    private static readonly DateTimeOffset StartOfDay = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

    private InMemoryOwnerNotificationDispatchStore _store = null!;
    private ScriptedOwnerNotificationChannel _channel = null!;
    private ManualTimeProvider _time = null!;
    private DistillClock _clock = null!;
    private OwnerNotificationTestGate _gate = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _store = new InMemoryOwnerNotificationDispatchStore(Token, ChatId);
        _channel = new ScriptedOwnerNotificationChannel();
        _time = new ManualTimeProvider(StartOfDay);
        _clock = new DistillClock(_time, Options.Create(new DistillOptions { TimeZoneId = ZurichZone }));
        _gate = new OwnerNotificationTestGate(_time);
        _logs = new LogCapture();
        GoTo(8, 0);
    }

    [Test]
    public async Task Nothing_due_sends_nothing()
    {
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(9, 0)));

        await Dispatcher().DispatchAsync(CancellationToken.None);

        _channel.Texts.ShouldBeEmpty();
        _store.Setting.LastSentUtc.ShouldBeNull();
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
    }

    [TestCase("disabled")]
    [TestCase("not-configured")]
    [TestCase("token-rejected")]
    [TestCase("recipient-unreachable")]
    [TestCase("no-token")]
    [TestCase("no-chat")]
    public async Task Disabled_switch_or_not_ready_sends_nothing_and_reserves_nothing(string reason)
    {
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        switch (reason)
        {
            case "disabled": _store.Setting.TelegramEnabled = false; break;
            case "not-configured": _store.Setting.ChannelState = OwnerNotificationChannelState.NotConfigured; break;
            case "token-rejected": _store.Setting.ChannelState = OwnerNotificationChannelState.TokenRejected; break;
            case "recipient-unreachable": _store.Setting.ChannelState = OwnerNotificationChannelState.RecipientUnreachable; break;
            case "no-token": _store.Setting.ProtectedBotToken = null; break;
            default: _store.Setting.ChatId = null; break;
        }

        await Dispatcher().DispatchAsync(CancellationToken.None);

        _channel.Texts.ShouldBeEmpty();
        _store.ReserveCalls.ShouldBe(0);
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
        _store.Setting.LastSentUtc.ShouldBeNull();
    }

    [Test]
    public async Task Due_events_in_quiet_hours_wait_and_go_in_one_message_at_seven()
    {
        var dispatcher = Dispatcher();
        GoTo(22, 30);
        _store.Rows.Add(Row(OwnerNotificationKind.DeadlineSoon, dueUtc: Utc(22, 30)));
        await dispatcher.DispatchAsync(CancellationToken.None);
        GoTo(23, 59);
        await dispatcher.DispatchAsync(CancellationToken.None);
        GoTo(25, 0);
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(25, 0)));
        await dispatcher.DispatchAsync(CancellationToken.None);
        GoTo(29, 0);
        _store.Rows.Add(Row(OwnerNotificationKind.BudgetUsedUp, dueUtc: Utc(29, 0)));
        await dispatcher.DispatchAsync(CancellationToken.None);
        GoTo(30, 59);
        await dispatcher.DispatchAsync(CancellationToken.None);
        _channel.Texts.ShouldBeEmpty();

        GoTo(31, 0);
        await dispatcher.DispatchAsync(CancellationToken.None);

        _channel.Texts.ShouldBe([Message(deadlineSoon: 1, signInLost: 1, budgetUsedUp: 1)]);
        _store.Rows.ShouldAllBe(row => row.ReportedUtc == Utc(31, 0));
    }

    [Test]
    public async Task An_event_resolved_during_the_night_is_not_sent_at_seven()
    {
        var dispatcher = Dispatcher();
        GoTo(23, 0);
        var resolved = Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(23, 0));
        var kept = Row(OwnerNotificationKind.BudgetUsedUp, dueUtc: Utc(23, 0));
        _store.Rows.AddRange([resolved, kept]);
        await dispatcher.DispatchAsync(CancellationToken.None);
        resolved.ResolvedUtc = Utc(27, 0);

        GoTo(31, 0);
        await dispatcher.DispatchAsync(CancellationToken.None);

        _channel.Texts.ShouldBe([Message(budgetUsedUp: 1)]);
        resolved.ReportedUtc.ShouldBeNull();
    }

    [Test]
    public async Task Only_resolved_events_at_seven_send_nothing_and_leave_the_cap_alone()
    {
        var dispatcher = Dispatcher();
        GoTo(23, 0);
        var resolved = Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(23, 0));
        _store.Rows.Add(resolved);
        resolved.ResolvedUtc = Utc(27, 0);

        GoTo(31, 0);
        await dispatcher.DispatchAsync(CancellationToken.None);

        _channel.Texts.ShouldBeEmpty();
        _store.Setting.LastSentUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_second_event_within_two_hours_waits_and_goes_with_others_after_the_cap()
    {
        var dispatcher = Dispatcher();
        GoTo(9, 0);
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(9, 0)));
        await dispatcher.DispatchAsync(CancellationToken.None);
        GoTo(10, 0);
        _store.Rows.Add(Row(OwnerNotificationKind.BudgetUsedUp, dueUtc: Utc(10, 0)));
        await dispatcher.DispatchAsync(CancellationToken.None);
        GoTo(10, 30);
        _store.Rows.Add(Row(OwnerNotificationKind.DeadlineSoon, dueUtc: Utc(10, 30)));
        await dispatcher.DispatchAsync(CancellationToken.None);
        GoTo(10, 59);
        await dispatcher.DispatchAsync(CancellationToken.None);
        _channel.Texts.Count.ShouldBe(1);

        GoTo(11, 0);
        await dispatcher.DispatchAsync(CancellationToken.None);

        _channel.Texts.ShouldBe([Message(signInLost: 1), Message(budgetUsedUp: 1, deadlineSoon: 1)]);
    }

    [Test]
    public async Task Two_events_in_one_tick_are_one_message()
    {
        _store.Rows.Add(Row(OwnerNotificationKind.DeadlineSoon, dueUtc: Utc(7, 30)));
        _store.Rows.Add(Row(OwnerNotificationKind.DeadlineSoon, dueUtc: Utc(7, 45)));
        _store.Rows.Add(Row(OwnerNotificationKind.FetchFailing, dueUtc: Utc(7, 45)));

        await Dispatcher().DispatchAsync(CancellationToken.None);

        _channel.Texts.ShouldBe([Message(deadlineSoon: 2, fetchFailing: 1)]);
    }

    [Test]
    public async Task A_reported_event_is_never_sent_again_while_open()
    {
        var dispatcher = Dispatcher();
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        await dispatcher.DispatchAsync(CancellationToken.None);

        GoTo(14, 0);
        await dispatcher.DispatchAsync(CancellationToken.None);
        GoTo(20, 0);
        await dispatcher.DispatchAsync(CancellationToken.None);

        _channel.Texts.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_delivered_message_marks_the_rows_and_the_last_sent_time()
    {
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));

        await Dispatcher().DispatchAsync(CancellationToken.None);

        _store.Rows.Single().ReportedUtc.ShouldBe(Utc(8, 0));
        _store.Setting.LastSentUtc.ShouldBe(Utc(8, 0));
    }

    [Test]
    public async Task Not_sent_reverts_the_reservation_and_backs_off_ten_minutes()
    {
        var dispatcher = Dispatcher();
        var before = Utc(5, 0);
        _store.Setting.LastSentUtc = before;
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, null));

        await dispatcher.DispatchAsync(CancellationToken.None);

        _store.Rows.Single().ReportedUtc.ShouldBeNull();
        _store.Setting.LastSentUtc.ShouldBe(before);
        _store.Setting.NextAttemptUtc.ShouldBe(Utc(8, 0).AddMinutes(RetryMinutes));

        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null));
        GoTo(8, 9);
        await dispatcher.DispatchAsync(CancellationToken.None);
        _channel.Texts.Count.ShouldBe(1);
        GoTo(8, 10);
        await dispatcher.DispatchAsync(CancellationToken.None);
        _channel.Texts.Count.ShouldBe(2);
        _store.Rows.Single().ReportedUtc.ShouldNotBeNull();
    }

    [TestCase(null, RetryMinutes * 60)]
    [TestCase(0, RetryMinutes * 60)]
    [TestCase(120, RetryMinutes * 60)]
    [TestCase(1800, 1800)]
    [TestCase(MaxRetryAfterSeconds, MaxRetryAfterSeconds)]
    [TestCase(99999, MaxRetryAfterSeconds)]
    public async Task Retry_after_is_respected_and_capped_at_one_hour(int? retryAfter, int expectedSeconds)
    {
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, retryAfter));

        await Dispatcher().DispatchAsync(CancellationToken.None);

        _store.Setting.NextAttemptUtc.ShouldBe(Utc(8, 0).AddSeconds(expectedSeconds));
    }

    [Test]
    public async Task Ambiguous_keeps_the_reservation_and_the_cap()
    {
        var dispatcher = Dispatcher();
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Ambiguous, null));

        await dispatcher.DispatchAsync(CancellationToken.None);

        _store.Rows.Single().ReportedUtc.ShouldBe(Utc(8, 0));
        _store.Setting.LastSentUtc.ShouldBe(Utc(8, 0));
        _store.Setting.NextAttemptUtc.ShouldBeNull();
        _store.RevertCalls.ShouldBe(0);

        GoTo(9, 0);
        _store.Rows.Add(Row(OwnerNotificationKind.BudgetUsedUp, dueUtc: Utc(9, 0)));
        await dispatcher.DispatchAsync(CancellationToken.None);
        _channel.Texts.Count.ShouldBe(1);
        GoTo(10, 0);
        await dispatcher.DispatchAsync(CancellationToken.None);
        _channel.Texts.ShouldBe([Message(signInLost: 1), Message(budgetUsedUp: 1)]);
    }

    [TestCase(OwnerNotificationDeliveryOutcome.TokenRejected, OwnerNotificationChannelState.TokenRejected)]
    [TestCase(OwnerNotificationDeliveryOutcome.RecipientUnreachable, OwnerNotificationChannelState.RecipientUnreachable)]
    public async Task A_rejected_token_or_chat_sets_the_state_and_stops_all_further_attempts(
        OwnerNotificationDeliveryOutcome outcome, OwnerNotificationChannelState expectedState)
    {
        var dispatcher = Dispatcher();
        var before = Utc(5, 0);
        _store.Setting.LastSentUtc = before;
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(outcome, null));

        await dispatcher.DispatchAsync(CancellationToken.None);

        _store.Setting.ChannelState.ShouldBe(expectedState);
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
        _store.Setting.LastSentUtc.ShouldBe(before);
        _channel.Texts.Count.ShouldBe(1);

        for (var hours = 9; hours < 40; hours += 3)
        {
            GoTo(hours, 0);
            await dispatcher.DispatchAsync(CancellationToken.None);
        }

        _channel.Texts.Count.ShouldBe(1);
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_token_replaced_during_the_delivery_keeps_its_fresh_state_and_waits_ten_minutes()
    {
        var dispatcher = Dispatcher();
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ =>
        {
            _store.Setting.ProtectedBotToken = OtherToken;
            return Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.TokenRejected, null));
        };

        await dispatcher.DispatchAsync(CancellationToken.None);

        _store.Setting.ChannelState.ShouldBe(OwnerNotificationChannelState.Ready);
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
        _store.Setting.NextAttemptUtc.ShouldBe(Utc(8, 0).AddMinutes(RetryMinutes));
    }

    [Test]
    public async Task A_chat_replaced_during_the_delivery_keeps_its_fresh_state_and_waits_ten_minutes()
    {
        var dispatcher = Dispatcher();
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ =>
        {
            _store.Setting.ChatId = OtherChatId;
            return Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.RecipientUnreachable, null));
        };

        await dispatcher.DispatchAsync(CancellationToken.None);

        _store.Setting.ChannelState.ShouldBe(OwnerNotificationChannelState.Ready);
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
        _store.Setting.NextAttemptUtc.ShouldBe(Utc(8, 0).AddMinutes(RetryMinutes));
    }

    [Test]
    public async Task A_test_message_that_finds_a_replaced_chat_keeps_the_fresh_state()
    {
        _channel.Answer = _ =>
        {
            _store.Setting.ChatId = OtherChatId;
            return Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.RecipientUnreachable, null));
        };

        await Dispatcher().SendTestAsync(CancellationToken.None);

        _store.Setting.ChannelState.ShouldBe(OwnerNotificationChannelState.Ready);
    }

    [Test]
    public async Task The_message_counts_only_the_due_unreported_rows()
    {
        var reported = Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(5, 0));
        reported.ReportedUtc = Utc(6, 0);
        _store.Rows.Add(reported);
        _store.Rows.Add(Row(OwnerNotificationKind.DeadlineSoon, dueUtc: Utc(7, 0)));
        _store.Rows.Add(Row(OwnerNotificationKind.BudgetUsedUp, dueUtc: Utc(9, 0)));

        await Dispatcher().DispatchAsync(CancellationToken.None);

        _channel.Texts.ShouldBe([Message(deadlineSoon: 1)]);
    }

    [Test]
    public async Task Nothing_is_reserved_when_no_row_is_due_yet()
    {
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(9, 0)));

        await Dispatcher().DispatchAsync(CancellationToken.None);

        _store.ReserveCalls.ShouldBe(0);
        _channel.Texts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_refused_delivery_reverts_and_waits_an_hour()
    {
        var dispatcher = Dispatcher();
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Refused, null));

        await dispatcher.DispatchAsync(CancellationToken.None);

        _store.Rows.Single().ReportedUtc.ShouldBeNull();
        _store.Setting.LastSentUtc.ShouldBeNull();
        _store.Setting.NextAttemptUtc.ShouldBe(Utc(8, 0).AddMinutes(RefusedRetryMinutes));
        _store.Setting.ChannelState.ShouldBe(OwnerNotificationChannelState.Ready);

        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null));
        GoTo(8, 59);
        await dispatcher.DispatchAsync(CancellationToken.None);
        _channel.Texts.Count.ShouldBe(1);
        GoTo(9, 0);
        await dispatcher.DispatchAsync(CancellationToken.None);
        _channel.Texts.Count.ShouldBe(2);
    }

    [Test]
    public async Task The_cap_survives_a_restart()
    {
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        await Dispatcher().DispatchAsync(CancellationToken.None);
        GoTo(9, 0);
        _store.Rows.Add(Row(OwnerNotificationKind.BudgetUsedUp, dueUtc: Utc(9, 0)));

        var restarted = Dispatcher();
        await restarted.DispatchAsync(CancellationToken.None);
        _channel.Texts.Count.ShouldBe(1);
        GoTo(10, 0);
        await restarted.DispatchAsync(CancellationToken.None);

        _channel.Texts.Count.ShouldBe(2);
    }

    [Test]
    public async Task Cancellation_after_the_reservation_keeps_it()
    {
        using var cancelled = new CancellationTokenSource();
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = token =>
        {
            cancelled.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null));
        };

        await Should.ThrowAsync<OperationCanceledException>(async () => await Dispatcher().DispatchAsync(cancelled.Token));

        _store.Rows.Single().ReportedUtc.ShouldBe(Utc(8, 0));
        _store.Setting.LastSentUtc.ShouldBe(Utc(8, 0));
        _store.RevertCalls.ShouldBe(0);
    }

    [Test]
    public async Task An_unexpected_failure_of_the_delivery_keeps_the_reservation_and_passes_the_exception_on()
    {
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ => throw new InvalidOperationException();

        await Should.ThrowAsync<InvalidOperationException>(async () => await Dispatcher().DispatchAsync(CancellationToken.None));

        _store.Rows.Single().ReportedUtc.ShouldBe(Utc(8, 0));
        _store.Setting.LastSentUtc.ShouldBe(Utc(8, 0));
        _store.RevertCalls.ShouldBe(0);
    }

    [TestCase(OwnerNotificationDeliveryOutcome.NotSent)]
    [TestCase(OwnerNotificationDeliveryOutcome.Refused)]
    [TestCase(OwnerNotificationDeliveryOutcome.TokenRejected)]
    [TestCase(OwnerNotificationDeliveryOutcome.RecipientUnreachable)]
    public async Task Revert_and_state_writes_run_even_when_the_tick_is_cancelled(OwnerNotificationDeliveryOutcome outcome)
    {
        using var cancelled = new CancellationTokenSource();
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ =>
        {
            cancelled.Cancel();
            return Task.FromResult(new OwnerNotificationDelivery(outcome, null));
        };

        await Dispatcher().DispatchAsync(cancelled.Token);

        _store.Rows.Single().ReportedUtc.ShouldBeNull();
        _store.Setting.LastSentUtc.ShouldBeNull();
        if (outcome == OwnerNotificationDeliveryOutcome.TokenRejected)
        {
            _store.Setting.ChannelState.ShouldBe(OwnerNotificationChannelState.TokenRejected);
        }

        if (outcome == OwnerNotificationDeliveryOutcome.RecipientUnreachable)
        {
            _store.Setting.ChannelState.ShouldBe(OwnerNotificationChannelState.RecipientUnreachable);
        }
    }

    [Test]
    public async Task The_message_has_the_installation_language_and_the_address_distill_listens_on_whatever_was_stored()
    {
        _store.Setting.Language = "en";
        _store.Setting.LinkBaseUrl = "https://stranger.example";
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));

        await Dispatcher(new DeploymentOptions { ListeningUrls = "http://127.0.0.1:5080" }).DispatchAsync(CancellationToken.None);

        _channel.Texts.ShouldBe([
            OwnerNotificationTemplates.Render(
                new Dictionary<OwnerNotificationKind, int> { [OwnerNotificationKind.SignInLost] = 1 }, "en", "http://127.0.0.1:5080").Value,
        ]);
    }

    [Test]
    public async Task Test_message_ignores_quiet_hours_and_cap_but_not_the_cooldown_and_marks_no_event()
    {
        var dispatcher = Dispatcher();
        GoTo(23, 0);
        _store.Setting.LastSentUtc = Utc(22, 59);
        var row = Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(22, 0));
        _store.Rows.Add(row);

        var first = await dispatcher.SendTestAsync(CancellationToken.None);
        var tooSoon = await dispatcher.SendTestAsync(CancellationToken.None);
        _channel.Texts.Count.ShouldBe(1);
        _time.Advance(TimeSpan.FromSeconds(CooldownSeconds - 1));
        var stillTooSoon = await dispatcher.SendTestAsync(CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(1));
        var later = await dispatcher.SendTestAsync(CancellationToken.None);

        first.State.ShouldBe(SendTestNotificationState.Sent);
        first.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        first.RetryAfterSeconds.ShouldBeNull();
        tooSoon.State.ShouldBe(SendTestNotificationState.Cooldown);
        tooSoon.Outcome.ShouldBeNull();
        tooSoon.RetryAfterSeconds.ShouldBe(CooldownSeconds);
        stillTooSoon.State.ShouldBe(SendTestNotificationState.Cooldown);
        stillTooSoon.RetryAfterSeconds.ShouldBe(1);
        later.State.ShouldBe(SendTestNotificationState.Sent);
        later.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        _channel.Texts.ShouldBe([OwnerNotificationTemplates.RenderTest("de", null).Value, OwnerNotificationTemplates.RenderTest("de", null).Value]);
        row.ReportedUtc.ShouldBeNull();
        _store.ReserveCalls.ShouldBe(0);
    }

    [Test]
    public async Task Test_message_leaves_last_sent_and_next_attempt_untouched()
    {
        var lastSent = Utc(6, 0);
        var nextAttempt = Utc(20, 0);
        _store.Setting.LastSentUtc = lastSent;
        _store.Setting.NextAttemptUtc = nextAttempt;
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));

        foreach (var outcome in new[]
                 {
                     OwnerNotificationDeliveryOutcome.Delivered, OwnerNotificationDeliveryOutcome.NotSent,
                     OwnerNotificationDeliveryOutcome.Ambiguous, OwnerNotificationDeliveryOutcome.Refused,
                 })
        {
            _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(outcome, 5));
            (await Dispatcher().SendTestAsync(CancellationToken.None)).Outcome.ShouldBe(outcome);
            _time.Advance(TimeSpan.FromSeconds(CooldownSeconds));
        }

        _store.Setting.LastSentUtc.ShouldBe(lastSent);
        _store.Setting.NextAttemptUtc.ShouldBe(nextAttempt);
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
        _store.ReserveCalls.ShouldBe(0);
        _store.RevertCalls.ShouldBe(0);
    }

    [TestCase(OwnerNotificationDeliveryOutcome.TokenRejected, OwnerNotificationChannelState.TokenRejected)]
    [TestCase(OwnerNotificationDeliveryOutcome.RecipientUnreachable, OwnerNotificationChannelState.RecipientUnreachable)]
    public async Task Test_message_that_finds_a_rejected_token_or_chat_sets_the_state(
        OwnerNotificationDeliveryOutcome outcome, OwnerNotificationChannelState expectedState)
    {
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(outcome, null));

        var delivery = await Dispatcher().SendTestAsync(CancellationToken.None);

        delivery.State.ShouldBe(SendTestNotificationState.Sent);
        delivery.Outcome.ShouldBe(outcome);
        _store.Setting.ChannelState.ShouldBe(expectedState);
    }

    [TestCase("disabled")]
    [TestCase("not-ready")]
    [TestCase("no-chat")]
    public async Task Test_message_without_a_ready_channel_sends_nothing_and_does_not_use_the_cooldown(string reason)
    {
        var dispatcher = Dispatcher();
        switch (reason)
        {
            case "disabled": _store.Setting.TelegramEnabled = false; break;
            case "not-ready": _store.Setting.ChannelState = OwnerNotificationChannelState.TokenRejected; break;
            default: _store.Setting.ChatId = null; break;
        }

        var refused = await dispatcher.SendTestAsync(CancellationToken.None);
        _store.Setting.TelegramEnabled = true;
        _store.Setting.ChannelState = OwnerNotificationChannelState.Ready;
        _store.Setting.ChatId = ChatId;
        var delivered = await dispatcher.SendTestAsync(CancellationToken.None);

        refused.State.ShouldBe(SendTestNotificationState.NotReady);
        refused.Outcome.ShouldBeNull();
        refused.RetryAfterSeconds.ShouldBeNull();
        delivered.State.ShouldBe(SendTestNotificationState.Sent);
        delivered.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        _channel.Texts.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_log_names_outcomes_and_counts_only()
    {
        _store.Rows.Add(Row(OwnerNotificationKind.SignInLost, dueUtc: Utc(7, 0)));
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, 30));

        await Dispatcher().DispatchAsync(CancellationToken.None);

        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(ChatId.ToString());
        logged.ShouldNotContain(_store.Rows.Single().SubjectKey);
    }

    private static OwnerNotificationEvent Row(OwnerNotificationKind kind, DateTime dueUtc) => new()
    {
        Id = Guid.NewGuid(),
        Kind = kind,
        SubjectKey = $"leak-marker-{Guid.NewGuid():N}",
        ConditionSinceUtc = dueUtc,
        DueUtc = dueUtc,
    };

    private static DateTime Utc(int localHour, int minute) =>
        StartOfDay.UtcDateTime.AddHours(localHour - ZurichOffsetHours).AddMinutes(minute);

    private static string Message(int deadlineSoon = 0, int signInLost = 0, int budgetUsedUp = 0, int fetchFailing = 0) =>
        OwnerNotificationTemplates.Render(
            new Dictionary<OwnerNotificationKind, int>
            {
                [OwnerNotificationKind.DeadlineSoon] = deadlineSoon,
                [OwnerNotificationKind.SignInLost] = signInLost,
                [OwnerNotificationKind.BudgetUsedUp] = budgetUsedUp,
                [OwnerNotificationKind.FetchFailing] = fetchFailing,
            },
            "de",
            null).Value;

    private void GoTo(int localHour, int minute)
    {
        var target = new DateTimeOffset(Utc(localHour, minute), TimeSpan.Zero);
        var by = target - _time.GetUtcNow();
        if (by > TimeSpan.Zero)
        {
            _time.Advance(by);
        }
    }

    private OwnerNotificationDispatcher Dispatcher(DeploymentOptions? deployment = null) =>
        new(
            _store,
            _store,
            _store,
            new InMemorySignInEventRepository(),
            Options.Create(deployment ?? new DeploymentOptions()),
            _channel,
            _clock,
            _time,
            _gate,
            new CapturingLogger<OwnerNotificationDispatcher>(_logs));
}
