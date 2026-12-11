// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Time;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The security alerts of delivery L10 from the row in the sign-in log to the message: detector, ledger and dispatcher with in-memory
/// stores, a scripted channel and a manual clock in the Europe/Zurich zone (winter time, UTC+1). Each trigger makes exactly one message,
/// a failed attempt none; the quiet hours and the cap of the other notifications do not hold an alert and an alert does not move them;
/// the limits of changes and of locks are apart and end in one summary; without a recipient nothing is sent and nothing is kept for
/// later; in the internet mode the switch cannot silence an alert; the message follows the language of the settings.
/// </summary>
[TestFixture]
public class SecurityAlertDispatchTests
{
    private const string ZurichZone = "Europe/Zurich";
    private const string Token = "protected-token-blob";
    private const long ChatId = 4711004711;
    private const int ZurichOffsetHours = 1;
    private const string Address = "203.0.113.7";
    private const int WaitAttempts = 200;
    private const int WaitStepMilliseconds = 10;

    private static readonly SignInDevice Device = new(DevicePlatform.IPhone, DeviceBrowser.Safari, Address);

    private static readonly DateTimeOffset StartOfDay = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

    private InMemoryOwnerNotificationDispatchStore _store = null!;
    private InMemorySignInEventRepository _signIns = null!;
    private ScriptedOwnerNotificationChannel _channel = null!;
    private ManualTimeProvider _time = null!;
    private DistillClock _clock = null!;
    private LogCapture _logs = null!;
    private DeploymentMode _mode;

    [SetUp]
    public void SetUp()
    {
        _store = new InMemoryOwnerNotificationDispatchStore(Token, ChatId);
        _signIns = new InMemorySignInEventRepository();
        _channel = new ScriptedOwnerNotificationChannel();
        _time = new ManualTimeProvider(StartOfDay);
        _clock = new DistillClock(_time, Options.Create(new DistillOptions { TimeZoneId = ZurichZone }));
        _logs = new LogCapture();
        _mode = DeploymentMode.Local;
        GoTo(8, 0);
    }

    private static IEnumerable<TestCaseData> Triggers()
    {
        yield return new TestCaseData(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey);
        yield return new TestCaseData(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordRecoveryCode);
        yield return new TestCaseData(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordTotp);
        yield return new TestCaseData(SignInEventKind.Setup, SignInEventOutcome.Succeeded, OwnerAuthMethod.Password);
        yield return new TestCaseData(SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, null);
        yield return new TestCaseData(SignInEventKind.SignOutEverywhere, SignInEventOutcome.Succeeded, null);
        yield return new TestCaseData(SignInEventKind.SignInReset, SignInEventOutcome.Succeeded, null);
        yield return new TestCaseData(SignInEventKind.TotpEnabled, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordTotp);
        yield return new TestCaseData(SignInEventKind.TotpDisabled, SignInEventOutcome.Succeeded, null);
        yield return new TestCaseData(SignInEventKind.RecoveryCodesRenewed, SignInEventOutcome.Succeeded, null);
        yield return new TestCaseData(SignInEventKind.PasskeyAdded, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey);
        yield return new TestCaseData(SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, null);
        yield return new TestCaseData(SignInEventKind.LocksLifted, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey);
        yield return new TestCaseData(SignInEventKind.PasswordPathLocked, SignInEventOutcome.Failed, OwnerAuthMethod.Password);
        yield return new TestCaseData(SignInEventKind.RecoveryPathLocked, SignInEventOutcome.Failed, OwnerAuthMethod.PasswordRecoveryCode);
    }

    [TestCaseSource(nameof(Triggers))]
    public async Task Every_trigger_makes_exactly_one_message(SignInEventKind kind, SignInEventOutcome outcome, OwnerAuthMethod? method)
    {
        var row = Log(kind, outcome, method, Utc(8, 0));

        await TickAsync();
        await TickAsync();
        GoTo(9, 0);
        await TickAsync();

        _channel.Texts.ShouldBe([Expected(row)]);
    }

    [TestCase(SignInEventKind.SignIn, SignInEventOutcome.Failed)]
    [TestCase(SignInEventKind.SecondFactorRefused, SignInEventOutcome.Failed)]
    [TestCase(SignInEventKind.PasskeyAdded, SignInEventOutcome.Failed)]
    [TestCase(SignInEventKind.PasswordChange, SignInEventOutcome.Failed)]
    [TestCase(SignInEventKind.TotpEnabled, SignInEventOutcome.Failed)]
    [TestCase(SignInEventKind.Setup, SignInEventOutcome.Failed)]
    [TestCase(SignInEventKind.StepUp, SignInEventOutcome.Succeeded)]
    [TestCase(SignInEventKind.StepUp, SignInEventOutcome.Failed)]
    [TestCase(SignInEventKind.SignOut, SignInEventOutcome.Succeeded)]
    [TestCase(SignInEventKind.DeviceSignOut, SignInEventOutcome.Succeeded)]
    [TestCase(SignInEventKind.AddressLocked, SignInEventOutcome.Failed)]
    [TestCase(SignInEventKind.PasswordChangeLocked, SignInEventOutcome.Failed)]
    [TestCase(SignInEventKind.StepUpLocked, SignInEventOutcome.Failed)]
    public async Task A_failed_attempt_and_a_step_of_one_session_make_no_message(SignInEventKind kind, SignInEventOutcome outcome)
    {
        Log(kind, outcome, OwnerAuthMethod.Password, Utc(8, 0));

        await TickAsync();

        _channel.Texts.ShouldBeEmpty();
        _store.Rows.ShouldBeEmpty();
    }

    [Test]
    public void Only_the_protected_changes_of_a_restricted_session_are_an_alert_when_announced()
    {
        var announced = Enum.GetValues<SignInEventKind>().Where(kind => SecurityAlertTriggers.IsAlert(kind, SignInEventOutcome.Announced)).ToList();

        announced.ShouldBe(
            [
                SignInEventKind.PasswordChange, SignInEventKind.PasswordPathLocked, SignInEventKind.RecoveryPathLocked,
                SignInEventKind.TotpEnabled, SignInEventKind.TotpDisabled, SignInEventKind.RecoveryCodesRenewed, SignInEventKind.PasskeyRemoved,
            ],
            ignoreOrder: true);
    }

    [Test]
    public async Task The_alerts_of_the_recovery_way_are_never_folded_into_a_summary_by_a_flood_of_other_changes()
    {
        for (var index = 0; index < SecurityAlertRules.MaxChangeAlertsPerWindow; index++)
        {
            var floodedAt = Utc(7, 40).AddMinutes(index);
            _store.Rows.Add(new OwnerNotificationEvent
            {
                Id = Guid.NewGuid(),
                Kind = OwnerNotificationKind.Security,
                SubjectKey = SecurityAlertKey.ChangePrefix + Guid.NewGuid().ToString("N"),
                ConditionSinceUtc = floodedAt,
                DueUtc = floodedAt,
                ReportedUtc = floodedAt,
                ResolvedUtc = floodedAt,
            });
        }

        var signIn = Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordRecoveryCode, Utc(8, 0));
        var passkey = Log(SignInEventKind.PasskeyAdded, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 1));
        var password = Log(SignInEventKind.PasswordChange, SignInEventOutcome.Announced, OwnerAuthMethod.Password, Utc(8, 2));
        var removal = Log(SignInEventKind.PasskeyRemoved, SignInEventOutcome.Announced, OwnerAuthMethod.Passkey, Utc(8, 3));
        var other = Log(SignInEventKind.SignOutEverywhere, SignInEventOutcome.Succeeded, null, Utc(8, 4));
        GoTo(8, 5);

        await TickAsync();

        _channel.Texts.ShouldBe([Expected(signIn), Expected(passkey), Expected(password), Expected(removal)]);
        _store.Rows.Single(alert => alert.SubjectKey.EndsWith(other.Id.ToString("N"), StringComparison.Ordinal)).ReportedUtc.ShouldBeNull();
    }

    [Test]
    public async Task Reminders_and_cancels_of_the_recovery_way_are_never_folded_even_beyond_the_limit()
    {
        var rows = new List<SignInEvent>();
        for (var index = 0; index <= SecurityAlertRules.MaxChangeAlertsPerWindow; index++)
        {
            var reminder = Log(SignInEventKind.PasskeyAdded, SignInEventOutcome.Reminder, null, Utc(8, index));
            reminder.EffectiveUtc = Utc(10, index);
            rows.Add(reminder);
        }

        rows.Add(Log(SignInEventKind.PendingChangesCancelled, SignInEventOutcome.Succeeded, null, Utc(8, 30)));
        GoTo(8, 31);

        await TickAsync();

        _channel.Texts.ShouldBe(rows.Select(Expected).ToList());
        _channel.Texts[0].ShouldContain("10:00");
    }

    [Test]
    public async Task An_announced_change_names_when_it_may_be_done_and_how_to_cancel_it()
    {
        Log(SignInEventKind.PasskeyRemoved, SignInEventOutcome.Announced, OwnerAuthMethod.Passkey, Utc(8, 0));

        await TickAsync();

        _channel.Texts.Single().ShouldBe(
            "Bei Distill wurde angekündigt, einen Passkey zu entfernen: iPhone Safari, IP 203.0.113.7, 08:00.\n"
            + "Die Sitzung, die mit einem Wiederherstellungscode angemeldet ist, kann das ab 2026-12-04 08:00 tun, wenn es niemand vorher abbricht.\n"
            + "Nicht du? Melde dich mit einem Passkey oder mit Passwort und App-Code an: das bricht alle Ankündigungen ab und meldet die "
            + "Wiederherstellungs-Sitzungen ab. Ändere danach das Passwort und erstelle neue Wiederherstellungscodes.");
    }

    [Test]
    public void The_trigger_list_names_every_kind_of_the_log_on_purpose()
    {
        var alerts = Enum.GetValues<SignInEventKind>()
            .Where(kind => SecurityAlertTriggers.IsAlert(kind, SignInEventOutcome.Succeeded) || SecurityAlertTriggers.IsAlert(kind, SignInEventOutcome.Failed))
            .ToList();

        alerts.ShouldBe(
            [
                SignInEventKind.SignIn, SignInEventKind.Setup, SignInEventKind.PasswordChange, SignInEventKind.SignOutEverywhere,
                SignInEventKind.PasswordPathLocked, SignInEventKind.RecoveryPathLocked, SignInEventKind.SignInReset,
                SignInEventKind.TotpEnabled, SignInEventKind.TotpDisabled, SignInEventKind.RecoveryCodesRenewed,
                SignInEventKind.PasskeyAdded, SignInEventKind.PasskeyRemoved, SignInEventKind.LocksLifted,
                SignInEventKind.NotificationRecipientChanged, SignInEventKind.NotificationRecipientRemoved,
                SignInEventKind.LlmProviderEndpointChanged, SignInEventKind.PendingChangesCancelled,
                SignInEventKind.PrivateDestinationsChanged,
            ],
            ignoreOrder: true);
    }

    [Test]
    public async Task An_alert_at_night_goes_at_once_and_leaves_the_schedule_of_the_other_notifications_alone()
    {
        GoTo(27, 0);
        _store.Setting.LastSentUtc = Utc(26, 30);
        _store.Rows.Add(Situation(OwnerNotificationKind.DeadlineSoon, Utc(27, 0)));
        Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(27, 0));

        await TickAsync();

        _channel.Texts.Count.ShouldBe(1);
        _channel.Texts[0].ShouldStartWith("Neue Anmeldung bei Distill");
        _store.Setting.LastSentUtc.ShouldBe(Utc(26, 30));
        _store.Setting.NextAttemptUtc.ShouldBeNull();
        _store.Rows.Single(row => row.Kind == OwnerNotificationKind.DeadlineSoon).ReportedUtc.ShouldBeNull();

        GoTo(31, 0);
        await TickAsync();

        _channel.Texts.Count.ShouldBe(2);
        _channel.Texts[1].ShouldStartWith("Distill: Es gibt etwas zu tun.");
    }

    [Test]
    public async Task The_cap_of_two_hours_does_not_hold_an_alert()
    {
        _store.Setting.LastSentUtc = Utc(7, 59);
        Log(SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, null, Utc(8, 0));

        await TickAsync();

        _channel.Texts.Count.ShouldBe(1);
        _store.Setting.LastSentUtc.ShouldBe(Utc(7, 59));
    }

    [Test]
    public async Task A_flood_of_changes_gives_four_alerts_and_one_summary_per_hour()
    {
        for (var minute = 0; minute < 8; minute++)
        {
            Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0).AddSeconds(-minute));
        }

        await TickAsync();
        GoTo(8, 30);
        Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 30));
        await TickAsync();

        _channel.Texts.Count.ShouldBe(SecurityAlertRules.MaxChangeAlertsPerWindow);
        _channel.Texts.Take(SecurityAlertRules.MaxChangeAlertsPerWindow - 1).ShouldAllBe(text => text.StartsWith("Neue Anmeldung bei Distill"));
        _channel.Texts.Last().ShouldBe(OwnerNotificationTemplates.RenderSecuritySummary(4, "de").Value);

        GoTo(9, 1);
        await TickAsync();

        _channel.Texts.Count.ShouldBe(SecurityAlertRules.MaxChangeAlertsPerWindow + 1);
        _channel.Texts.Last().ShouldStartWith("Neue Anmeldung bei Distill");
    }

    [Test]
    public async Task Locks_have_their_own_limit_and_cannot_hide_a_new_sign_in()
    {
        for (var second = 0; second < 20; second++)
        {
            Log(SignInEventKind.PasswordPathLocked, SignInEventOutcome.Failed, OwnerAuthMethod.Password, Utc(8, 0).AddSeconds(-second));
        }

        await TickAsync();
        GoTo(8, 5);
        var signIn = Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordRecoveryCode, Utc(8, 5));
        Log(SignInEventKind.PasswordPathLocked, SignInEventOutcome.Failed, OwnerAuthMethod.Password, Utc(8, 5));
        await TickAsync();

        _channel.Texts.Count.ShouldBe(SecurityAlertRules.MaxLockAlertsPerWindow + 1);
        _channel.Texts[0].ShouldStartWith("Distill hat die Anmeldung mit Passwort");
        _channel.Texts[1].ShouldBe(OwnerNotificationTemplates.RenderSecuritySummary(19, "de").Value);
        _channel.Texts[2].ShouldBe(Expected(signIn));
    }

    [Test]
    public async Task The_limit_survives_a_restart_because_it_is_counted_from_the_ledger()
    {
        for (var second = 0; second < 6; second++)
        {
            Log(SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0).AddSeconds(-second));
        }

        await TickAsync();
        GoTo(8, 10);
        Log(SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 10));
        await TickAsync();

        _channel.Texts.Count.ShouldBe(SecurityAlertRules.MaxChangeAlertsPerWindow);
    }

    [TestCase("disabled")]
    [TestCase("no-token")]
    [TestCase("no-chat")]
    [TestCase("token-rejected")]
    public async Task Without_a_recipient_nothing_is_sent_and_the_alert_waits_for_the_next_recipient(string reason)
    {
        switch (reason)
        {
            case "disabled": _store.Setting.TelegramEnabled = false; break;
            case "no-token": _store.Setting.ProtectedBotToken = null; break;
            case "no-chat": _store.Setting.ChatId = null; break;
            default: _store.Setting.ChannelState = OwnerNotificationChannelState.TokenRejected; break;
        }

        var row = Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));
        await TickAsync();

        _channel.Texts.ShouldBeEmpty();
        _store.Rows.ShouldAllBe(alert => alert.ResolvedUtc == null && alert.ReportedUtc == null);

        _store.Setting.TelegramEnabled = true;
        _store.Setting.ProtectedBotToken = Token;
        _store.Setting.ChatId = ChatId;
        _store.Setting.ChannelState = OwnerNotificationChannelState.Ready;
        GoTo(8, 5);
        await TickAsync();

        _channel.Texts.ShouldBe([Expected(row)]);
    }

    [Test]
    public async Task Alerts_that_waited_longer_than_the_age_limit_go_in_one_summary()
    {
        _store.Setting.ChatId = null;
        Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));
        Log(SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 1));
        GoTo(8, 2);
        await TickAsync();
        _store.Setting.ChatId = ChatId;
        GoTo(8 + SecurityAlertRules.MaxAgeHours, 30);

        await TickAsync();

        _channel.Texts.ShouldBe([OwnerNotificationTemplates.RenderSecuritySummary(2, "de").Value]);
        _store.Rows.ShouldAllBe(alert => alert.ReportedUtc != null);
    }

    [Test]
    public async Task Alerts_of_the_recovery_way_that_waited_longer_than_the_age_limit_still_go_one_by_one()
    {
        _store.Setting.ChatId = null;
        var signIn = Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordRecoveryCode, Utc(8, 0));
        var announced = Log(SignInEventKind.PasswordChange, SignInEventOutcome.Announced, OwnerAuthMethod.Password, Utc(8, 1));
        GoTo(8, 2);
        await TickAsync();
        _store.Setting.ChatId = ChatId;
        GoTo(8 + SecurityAlertRules.MaxAgeHours, 30);

        await TickAsync();

        _channel.Texts.ShouldBe([Expected(signIn), Expected(announced)]);
    }

    [Test]
    public async Task A_summary_uses_one_message_of_the_budget()
    {
        var summedAt = Utc(7, 50);
        for (var index = 0; index <= SecurityAlertRules.MaxChangeAlertsPerWindow; index++)
        {
            _store.Rows.Add(new OwnerNotificationEvent
            {
                Id = Guid.NewGuid(),
                Kind = OwnerNotificationKind.Security,
                SubjectKey = SecurityAlertKey.ChangePrefix + Guid.NewGuid().ToString("N"),
                ConditionSinceUtc = summedAt,
                DueUtc = summedAt,
                ReportedUtc = summedAt,
                ResolvedUtc = summedAt,
            });
        }

        var row = Log(SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));
        await TickAsync();

        _channel.Texts.ShouldBe([Expected(row)]);
        (await _store.CountReportedSinceAsync(SecurityAlertKey.ChangePrefix, Utc(7, 0), CancellationToken.None)).ShouldBe(2);
    }

    [Test]
    public async Task A_recipient_change_warns_the_old_recipient_with_every_waiting_alert_first()
    {
        var signIn = Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));

        await Warning().WarnAsync(SignInEventKind.NotificationRecipientRemoved, Device, CancellationToken.None);

        var change = _signIns.Rows.Single(row => row.Kind == SignInEventKind.NotificationRecipientRemoved);
        change.Outcome.ShouldBe(SignInEventOutcome.Succeeded);
        change.Ip.ShouldBe(Address);
        _channel.Texts.ShouldBe([Expected(change), Expected(signIn)]);
        _store.Rows.ShouldAllBe(alert => alert.ReportedUtc != null);
    }

    [Test]
    public async Task A_recipient_change_goes_first_on_its_own_beyond_the_budget_and_the_rest_as_one_summary()
    {
        for (var message = 0; message < SecurityAlertRules.MaxChangeAlertsPerWindow; message++)
        {
            var at = Utc(7, 40).AddMinutes(message);
            _store.Rows.Add(new OwnerNotificationEvent
            {
                Id = Guid.NewGuid(),
                Kind = OwnerNotificationKind.Security,
                SubjectKey = SecurityAlertKey.ChangePrefix + Guid.NewGuid().ToString("N"),
                ConditionSinceUtc = at,
                DueUtc = at,
                ReportedUtc = at,
                ResolvedUtc = at,
            });
        }

        Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(7, 58));
        Log(SignInEventKind.PasskeyAdded, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(7, 59));
        await new SecurityAlertDetector(_signIns, _store, _store, _clock).DetectAsync(CancellationToken.None);
        foreach (var waiting in _store.Rows.Where(alert => alert.ReportedUtc is null))
        {
            waiting.DueUtc = Utc(9, 0);
        }

        await Warning().WarnAsync(SignInEventKind.NotificationRecipientChanged, Device, CancellationToken.None);

        var change = _signIns.Rows.Single(row => row.Kind == SignInEventKind.NotificationRecipientChanged);
        _channel.Texts.ShouldBe([Expected(change), OwnerNotificationTemplates.RenderSecuritySummary(2, "de").Value]);
        _store.Rows.ShouldAllBe(alert => alert.ReportedUtc != null);
    }

    [Test]
    public async Task The_change_alert_is_tried_once_more_after_a_failure_that_did_not_leave()
    {
        var answers = new Queue<OwnerNotificationDeliveryOutcome>([OwnerNotificationDeliveryOutcome.NotSent, OwnerNotificationDeliveryOutcome.Delivered]);
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(answers.Dequeue(), null));

        await Warning().WarnAsync(SignInEventKind.NotificationRecipientRemoved, Device, CancellationToken.None);

        var change = _signIns.Rows.Single();
        _channel.Texts.ShouldBe([Expected(change), Expected(change)]);
        _store.Rows.Single().ReportedUtc.ShouldNotBeNull();
        _logs.Messages.ShouldNotContain(message => message.Contains("without the old recipient", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_flood_wait_of_a_few_seconds_is_waited_before_the_retry_and_a_refusal_is_not_retried()
    {
        var answers = new Queue<OwnerNotificationDelivery>(
        [
            new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, SecurityAlertRules.MaxRecipientRetryWaitSeconds),
            new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null),
        ]);
        _channel.Answer = _ => Task.FromResult(answers.Dequeue());

        var warning = Warning().WarnAsync(SignInEventKind.NotificationRecipientRemoved, Device, CancellationToken.None);
        await WaitForAsync(() => _channel.Texts.Count == 1);
        _channel.Texts.Count.ShouldBe(1);
        _time.Advance(TimeSpan.FromSeconds(SecurityAlertRules.MaxRecipientRetryWaitSeconds));
        await warning;

        _channel.Texts.Count.ShouldBe(2);
        _store.Rows.Single().ReportedUtc.ShouldNotBeNull();

        _channel.Texts.Clear();
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Refused, null));
        await Warning().WarnAsync(SignInEventKind.NotificationRecipientChanged, Device, CancellationToken.None);
        _channel.Texts.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_longer_flood_wait_is_not_retried_within_the_warning()
    {
        _channel.Answer = _ => Task.FromResult(
            new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, SecurityAlertRules.MaxRecipientRetryWaitSeconds + 1));

        await Warning().WarnAsync(SignInEventKind.NotificationRecipientRemoved, Device, CancellationToken.None);

        _channel.Texts.Count.ShouldBe(1);
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
    }

    [Test]
    public async Task Recipient_changes_have_their_own_cap_and_never_use_the_budget_of_other_alerts()
    {
        for (var round = 0; round < SecurityAlertRules.MaxRecipientAlertsPerWindow + 2; round++)
        {
            await Warning().WarnAsync(SignInEventKind.NotificationRecipientRemoved, Device, CancellationToken.None);
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        _channel.Texts.Count.ShouldBe(SecurityAlertRules.MaxRecipientAlertsPerWindow);
        _store.Rows.ShouldAllBe(alert => alert.SubjectKey.StartsWith(SecurityAlertKey.RecipientPrefix, StringComparison.Ordinal));
        _store.Rows.Count(alert => alert.ReportedUtc == null).ShouldBe(2);
        (await _store.CountReportedSinceAsync(SecurityAlertKey.ChangePrefix, Utc(7, 0), CancellationToken.None)).ShouldBe(0);

        var signIn = Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 1));
        GoTo(8, 2);
        await TickAsync();

        _channel.Texts.ShouldContain(Expected(signIn));
        _store.Rows.Count(alert => alert.ReportedUtc == null).ShouldBe(2);
    }

    [Test]
    public async Task Above_the_recipient_cap_the_other_open_alerts_still_reach_the_old_recipient_before_the_change()
    {
        for (var round = 0; round < SecurityAlertRules.MaxRecipientAlertsPerWindow; round++)
        {
            await Warning().WarnAsync(SignInEventKind.NotificationRecipientRemoved, Device, CancellationToken.None);
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        _channel.Texts.Clear();
        var signIn = Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));

        await Warning().WarnAsync(SignInEventKind.NotificationRecipientChanged, Device, CancellationToken.None);

        _channel.Texts.ShouldBe([Expected(signIn)]);
        _store.Rows.Where(alert => alert.SubjectKey.StartsWith(SecurityAlertKey.RecipientPrefix, StringComparison.Ordinal))
            .Count(alert => alert.ReportedUtc == null).ShouldBe(1);
    }

    [Test]
    public async Task A_failed_detection_still_sends_the_open_alerts_and_logs_the_untold_change()
    {
        var signIn = Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));
        await new SecurityAlertDetector(_signIns, _store, _store, _clock).DetectAsync(CancellationToken.None);
        var failing = Substitute.For<ISignInEventRepository>();
        failing.ListAlertsSinceAsync(default, default).ReturnsForAnyArgs(
            Task.FromException<IReadOnlyList<SignInEvent>>(new InvalidOperationException()));

        await Warning(new SecurityAlertDetector(failing, _store, _store, _clock))
            .WarnAsync(SignInEventKind.NotificationRecipientChanged, Device, CancellationToken.None);

        _channel.Texts.ShouldBe([Expected(signIn)]);
        _logs.Messages.ShouldContain(message => message.Contains("Detecting", StringComparison.Ordinal)
            && message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        _logs.Messages.ShouldContain(message => message.Contains("without the old recipient being told", StringComparison.Ordinal));
    }

    [Test]
    public async Task In_the_local_mode_switching_off_warns_first_and_in_the_internet_mode_it_does_not()
    {
        await Warning().WarnBeforeSwitchOffAsync(Device, CancellationToken.None);
        _mode = DeploymentMode.Internet;
        await Warning().WarnBeforeSwitchOffAsync(Device, CancellationToken.None);

        var change = _signIns.Rows.Single();
        change.Kind.ShouldBe(SignInEventKind.NotificationRecipientRemoved);
        _channel.Texts.ShouldBe([Expected(change)]);
    }

    [Test]
    public async Task An_alert_older_than_the_log_retention_is_resolved_even_without_a_recipient()
    {
        _store.Setting.ChatId = null;
        var old = Utc(8, 0).AddDays(-SignInEventDefaults.RetentionDays).AddMinutes(-1);
        _store.Rows.Add(new OwnerNotificationEvent
        {
            Id = Guid.NewGuid(),
            Kind = OwnerNotificationKind.Security,
            SubjectKey = SecurityAlertKey.ChangePrefix + Guid.NewGuid().ToString("N"),
            ConditionSinceUtc = old,
            DueUtc = old,
        });

        await TickAsync();

        _store.Rows.Single().ResolvedUtc.ShouldNotBeNull();
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_claim_time_has_whole_microseconds()
    {
        _time.Advance(TimeSpan.FromTicks(3));
        Log(SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, null, Utc(8, 0));

        await TickAsync();

        (_store.Rows.Single().ReportedUtc!.Value.Ticks % TimeSpan.TicksPerMicrosecond).ShouldBe(0);
    }

    [Test]
    public async Task A_warning_that_cannot_be_delivered_keeps_the_alerts_open_and_does_not_throw()
    {
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, null));
        Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));

        await Warning().WarnAsync(SignInEventKind.NotificationRecipientChanged, Device, CancellationToken.None);
        _store.Setting.ChatId = null;
        GoTo(9, 0);
        await TickAsync();

        _store.Rows.Count.ShouldBe(2);
        _store.Rows.ShouldAllBe(alert => alert.ReportedUtc == null && alert.ResolvedUtc == null);
    }

    [Test]
    public async Task Without_a_recipient_a_change_writes_nothing()
    {
        _store.Setting.ChatId = null;

        await Warning().WarnAsync(SignInEventKind.NotificationRecipientChanged, Device, CancellationToken.None);

        _signIns.Rows.ShouldBeEmpty();
        _channel.Texts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cancellation_during_the_delivery_releases_the_claim()
    {
        _channel.Answer = _ => throw new OperationCanceledException();
        Log(SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, null, Utc(8, 0));
        await new SecurityAlertDetector(_signIns, _store, _store, _clock).DetectAsync(CancellationToken.None);

        await Should.ThrowAsync<OperationCanceledException>(() => Dispatcher().DispatchSecurityAsync(CancellationToken.None));

        _store.Rows.Single().ReportedUtc.ShouldBeNull();
        _store.Rows.Single().ResolvedUtc.ShouldBeNull();
    }

    [Test]
    public async Task In_the_internet_mode_the_switch_cannot_silence_an_alert()
    {
        _mode = DeploymentMode.Internet;
        _store.Setting.TelegramEnabled = false;
        _store.Rows.Add(Situation(OwnerNotificationKind.SignInLost, Utc(7, 0)));
        Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));

        await TickAsync();

        _channel.Texts.Count.ShouldBe(1);
        _channel.Texts[0].ShouldStartWith("Neue Anmeldung bei Distill");
    }

    [TestCase("en", "New sign-in to Distill")]
    [TestCase("fr", "Nouvelle connexion à Distill")]
    [TestCase("it", "Nuovo accesso a Distill")]
    [TestCase("de", "Neue Anmeldung bei Distill")]
    public async Task The_message_follows_the_language_of_the_profile(string language, string start)
    {
        _store.Setting.Language = language;
        Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));

        await TickAsync();

        _channel.Texts.Single().ShouldStartWith(start);
    }

    [Test]
    public async Task An_alert_older_than_the_window_of_the_log_is_never_sent()
    {
        Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0).AddHours(-SecurityAlertRules.MaxAgeHours).AddMinutes(-1));

        await TickAsync();

        _channel.Texts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_message_that_certainly_did_not_leave_is_tried_again_and_a_delivered_one_never()
    {
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, null));
        var row = Log(SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, null, Utc(8, 0));

        await TickAsync();
        GoTo(8, 1);
        await TickAsync();
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null));
        GoTo(8, SecurityAlertRules.RetryMinutes);
        await TickAsync();
        GoTo(8, 30);
        await TickAsync();

        _channel.Texts.ShouldBe([Expected(row), Expected(row)]);
        _store.Rows.Single().ReportedUtc.ShouldBe(Utc(8, SecurityAlertRules.RetryMinutes));
    }

    [Test]
    public async Task A_flood_wait_longer_than_the_retry_delay_is_kept()
    {
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, 600));
        Log(SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, null, Utc(8, 0));

        await TickAsync();

        _store.Rows.Single().DueUtc.ShouldBe(Utc(8, 10));
    }

    [Test]
    public async Task A_refused_message_waits_an_hour()
    {
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Refused, null));
        Log(SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, null, Utc(8, 0));

        await TickAsync();

        _store.Rows.Single().DueUtc.ShouldBe(Utc(9, 0));
    }

    [Test]
    public async Task An_ambiguous_message_is_not_sent_again()
    {
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Ambiguous, null));
        Log(SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, null, Utc(8, 0));

        await TickAsync();
        GoTo(8, 30);
        await TickAsync();

        _channel.Texts.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_rejected_token_keeps_the_alert_open_and_saves_the_channel_state()
    {
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.TokenRejected, null));
        Log(SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, null, Utc(8, 0));

        await TickAsync();

        _channel.Texts.Count.ShouldBe(1);
        _store.Setting.ChannelState.ShouldBe(OwnerNotificationChannelState.TokenRejected);
        _store.Rows.Single().ResolvedUtc.ShouldBeNull();
        _store.Rows.Single().ReportedUtc.ShouldBeNull();
    }

    [Test]
    public async Task The_ledger_leaves_an_open_alert_alone()
    {
        _channel.Answer = _ => Task.FromResult(new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, null));
        Log(SignInEventKind.PasskeyAdded, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));
        await TickAsync();

        await new OwnerNotificationLedger(_store, NullLogger<OwnerNotificationLedger>.Instance).ReconcileAsync([], Utc(8, 1), CancellationToken.None);

        _store.Rows.Single().ResolvedUtc.ShouldBeNull();
    }

    [TestCase(DeploymentMode.Local, true, true)]
    [TestCase(DeploymentMode.Local, false, false)]
    [TestCase(DeploymentMode.Internet, false, true)]
    public async Task The_overview_hides_alerts_and_says_whether_an_alert_would_arrive(DeploymentMode mode, bool switchOn, bool ready)
    {
        _store.Setting.TelegramEnabled = switchOn;
        _store.Rows.Add(new OwnerNotificationEvent
        {
            Id = Guid.NewGuid(),
            Kind = OwnerNotificationKind.Security,
            SubjectKey = $"security:change:{Guid.NewGuid():N}",
            ConditionSinceUtc = Utc(7, 0),
            DueUtc = Utc(7, 0),
        });
        var handler = new ListOpenOwnerNotificationsQueryHandler(_store, _store, _clock, Options.Create(new DeploymentOptions { Mode = mode }));

        var overview = await handler.Handle(new ListOpenOwnerNotificationsQuery(), CancellationToken.None);

        overview.Groups.ShouldBeEmpty();
        overview.SecurityAlertsReady.ShouldBe(ready);
    }

    [Test]
    public async Task The_log_names_outcome_and_count_only()
    {
        Log(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, Utc(8, 0));

        await TickAsync();

        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Address);
        logged.ShouldNotContain(_store.Rows.Single().SubjectKey);
        logged.ShouldNotContain("Anmeldung");
    }

    private async Task TickAsync()
    {
        await new SecurityAlertDetector(_signIns, _store, _store, _clock).DetectAsync(CancellationToken.None);
        var dispatcher = Dispatcher();
        await dispatcher.DispatchSecurityAsync(CancellationToken.None);
        await dispatcher.DispatchAsync(CancellationToken.None);
    }

    private SignInEvent Log(SignInEventKind kind, SignInEventOutcome outcome, OwnerAuthMethod? method, DateTime occurredUtc)
    {
        var row = new SignInEvent
        {
            Id = Guid.NewGuid(),
            OccurredUtc = occurredUtc,
            Kind = kind,
            Outcome = outcome,
            Method = method,
            Ip = Address,
            DevicePlatform = DevicePlatform.IPhone,
            DeviceBrowser = DeviceBrowser.Safari,
        };
        _signIns.Rows.Add(row);
        return row;
    }

    private string Expected(SignInEvent row) =>
        OwnerNotificationTemplates.RenderSecurity(
            new SecurityAlertFacts(
                row.Kind,
                row.Method,
                row.DevicePlatform,
                row.DeviceBrowser,
                row.Ip,
                TimeOnly.FromDateTime(_clock.GetLocalTime(row.OccurredUtc)),
                row.Outcome is SignInEventOutcome.Announced or SignInEventOutcome.Reminder
                    ? _clock.GetLocalTime(row.EffectiveUtc ?? row.OccurredUtc.AddHours(RecoveryRestrictionDefaults.WaitHours))
                    : null,
                row.Outcome == SignInEventOutcome.Reminder),
            "de").Value;

    private static OwnerNotificationEvent Situation(OwnerNotificationKind kind, DateTime dueUtc) => new()
    {
        Id = Guid.NewGuid(),
        Kind = kind,
        SubjectKey = $"deadline:{Guid.NewGuid():N}",
        ConditionSinceUtc = dueUtc,
        DueUtc = dueUtc,
    };

    private static DateTime Utc(int localHour, int minute) =>
        StartOfDay.UtcDateTime.AddHours(localHour - ZurichOffsetHours).AddMinutes(minute);

    private void GoTo(int localHour, int minute)
    {
        var target = new DateTimeOffset(Utc(localHour, minute), TimeSpan.Zero);
        var by = target - _time.GetUtcNow();
        if (by > TimeSpan.Zero)
        {
            _time.Advance(by);
        }
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < WaitAttempts && !condition(); attempt++)
        {
            await Task.Delay(WaitStepMilliseconds);
        }
    }

    private RecipientChangeWarning Warning(SecurityAlertDetector? detector = null) =>
        new(
            _store,
            Options.Create(new DeploymentOptions { Mode = _mode }),
            new SignInEventRecorder(_signIns, _time, new CapturingLogger<SignInEventRecorder>(_logs)),
            detector ?? new SecurityAlertDetector(_signIns, _store, _store, _clock),
            Dispatcher(),
            _time,
            new CapturingLogger<RecipientChangeWarning>(_logs));

    private OwnerNotificationDispatcher Dispatcher() =>
        new(
            _store,
            _store,
            _store,
            _signIns,
            Options.Create(new DeploymentOptions { Mode = _mode }),
            _channel,
            _clock,
            _time,
            new OwnerNotificationTestGate(_time),
            new CapturingLogger<OwnerNotificationDispatcher>(_logs));
}
