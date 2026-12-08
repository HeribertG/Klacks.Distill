// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The detector's reading of the four urgent situations from substitutes of the database reads, the usage and the pass status: the
/// range and key of a deadline, sign-in lost against fetch failing for every error code an account can carry, the polling switch, the
/// daily budget (stored plus unwritten tokens, 0 is no event) and a failed pass. No condition carries a name, a text or an error code.
/// </summary>
[TestFixture]
public class OwnerNotificationDetectorTests
{
    private const int Budget = 1000;
    private const int DefaultInterval = 15;
    private const int SlowInterval = 240;
    private const string KeyShape = "^[a-z0-9:-]{1,64}$";
    private const string NoteKey = "deadline:{0}:{1}";
    private const string DateFormat = "yyyyMMdd";
    private const string UnknownExceptionName = "SocketException";

    private static readonly DateTime Now = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);

    private IOwnerNotificationConditionSource _source = null!;
    private ILlmUsageReader _usage = null!;
    private IPipelineStatusStore _status = null!;
    private UsageRecordingBreaker _breaker = null!;
    private IPollingScheduleProvider _schedule = null!;
    private bool _ownerPolling;
    private bool _disabledByServer;
    private int _interval;
    private int _budget;
    private DateTime _now;

    [SetUp]
    public void SetUp()
    {
        _source = Substitute.For<IOwnerNotificationConditionSource>();
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs([]);
        _source.ListEnabledAccountStatesAsync(default).ReturnsForAnyArgs([]);
        _usage = Substitute.For<ILlmUsageReader>();
        _usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(0);
        _status = Substitute.For<IPipelineStatusStore>();
        _status.Snapshot().Returns(new PipelineStatusSnapshot(null, null));
        _breaker = new UsageRecordingBreaker();
        _schedule = Substitute.For<IPollingScheduleProvider>();
        _schedule.GetAsync(default).ReturnsForAnyArgs(_ => Task.FromResult(new EffectivePollingSchedule(_ownerPolling, _interval, _disabledByServer)));
        _ownerPolling = true;
        _disabledByServer = false;
        _interval = DefaultInterval;
        _budget = Budget;
        _now = Now;
    }

    [Test]
    public async Task The_deadline_range_is_today_and_tomorrow_and_each_note_is_one_condition()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs(
            [new OpenNoteDeadline(first, DateOnly.FromDateTime(_now)), new OpenNoteDeadline(second, DateOnly.FromDateTime(_now).AddDays(1))]);

        var found = await DetectAsync();

        await _source.Received(1).ListOpenDeadlinesAsync(
            DateOnly.FromDateTime(_now), DateOnly.FromDateTime(_now).AddDays(1), _now, Arg.Any<CancellationToken>());
        found.Count.ShouldBe(2);
        found.ShouldAllBe(condition => condition.Kind == OwnerNotificationKind.DeadlineSoon && condition.DueAfter == TimeSpan.Zero);
    }

    [Test]
    public async Task The_deadline_key_holds_the_note_and_the_deadline_date_only()
    {
        var note = Guid.NewGuid();
        var deadline = new DateOnly(2026, 12, 4);
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs([new OpenNoteDeadline(note, deadline)]);

        var found = await DetectAsync();

        found.Single().SubjectKey.ShouldBe(string.Format(NoteKey, note.ToString("N"), deadline.ToString(DateFormat)));
    }

    [Test]
    public async Task Tomorrow_then_today_gives_the_same_key()
    {
        var note = Guid.NewGuid();
        var deadline = new DateOnly(2026, 12, 4);
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs([new OpenNoteDeadline(note, deadline)]);

        var onTheDayBefore = (await DetectAsync()).Single().SubjectKey;
        _now = _now.AddDays(1);
        var onTheDay = (await DetectAsync()).Single().SubjectKey;

        onTheDay.ShouldBe(onTheDayBefore);
    }

    [Test]
    public async Task A_moved_deadline_is_another_key()
    {
        var note = Guid.NewGuid();
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs([new OpenNoteDeadline(note, new DateOnly(2026, 12, 4))]);
        var before = (await DetectAsync()).Single().SubjectKey;
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs([new OpenNoteDeadline(note, new DateOnly(2026, 12, 3))]);

        var after = (await DetectAsync()).Single().SubjectKey;

        after.ShouldNotBe(before);
    }

    [Test]
    public async Task Needs_sign_in_is_sign_in_lost_and_not_fetch_failing()
    {
        var account = Guid.NewGuid();
        Accounts((account, SourceKind.Imap, true, SourceAccountErrors.SignInRequired));

        var found = await DetectAsync();

        var condition = found.Single();
        condition.Kind.ShouldBe(OwnerNotificationKind.SignInLost);
        condition.SubjectKey.ShouldBe($"signin:{account:N}");
        condition.DueAfter.ShouldBe(TimeSpan.Zero);
    }

    [Test]
    public async Task Needs_sign_in_with_another_error_is_still_only_sign_in_lost()
    {
        Accounts((Guid.NewGuid(), SourceKind.Slack, true, SourceAccountErrors.SlackUnavailable));

        var found = await DetectAsync();

        found.Single().Kind.ShouldBe(OwnerNotificationKind.SignInLost);
    }

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    [TestCase(SourceKind.Imap)]
    public async Task The_sign_in_required_error_alone_is_sign_in_lost(SourceKind kind)
    {
        Accounts((Guid.NewGuid(), kind, false, SourceAccountErrors.SignInRequired));

        var found = await DetectAsync();

        found.Single().Kind.ShouldBe(OwnerNotificationKind.SignInLost);
    }

    [Test]
    public async Task Sign_in_lost_is_reported_with_polling_off()
    {
        _ownerPolling = false;
        Accounts((Guid.NewGuid(), SourceKind.Imap, true, null));

        var found = await DetectAsync();

        found.Single().Kind.ShouldBe(OwnerNotificationKind.SignInLost);
    }

    [TestCase(SourceAccountErrors.TelegramListIncomplete)]
    [TestCase(SourceAccountErrors.PrimaryDeviceIdle)]
    public async Task Ignored_error_codes_give_nothing(string error)
    {
        Accounts((Guid.NewGuid(), SourceKind.Telegram, false, error));

        var found = await DetectAsync();

        found.ShouldBeEmpty();
    }

    [Test]
    public async Task An_account_without_error_gives_nothing()
    {
        Accounts((Guid.NewGuid(), SourceKind.Imap, false, null));

        var found = await DetectAsync();

        found.ShouldBeEmpty();
    }

    [Test]
    public async Task An_exception_type_name_in_last_error_is_fetch_failing_after_three_hours()
    {
        var account = Guid.NewGuid();
        Accounts((account, SourceKind.Imap, false, UnknownExceptionName));

        var found = await DetectAsync();

        var condition = found.Single();
        condition.Kind.ShouldBe(OwnerNotificationKind.FetchFailing);
        condition.SubjectKey.ShouldBe($"fetch:{account:N}");
        condition.DueAfter.ShouldBe(TimeSpan.FromHours(OwnerNotificationRules.FetchFailureHours));
        condition.DueAfter.ShouldBe(TimeSpan.FromHours(3));
    }

    [Test]
    public async Task With_polling_off_a_mail_account_error_is_no_condition_but_a_linked_device_error_is()
    {
        _ownerPolling = false;
        var device = Guid.NewGuid();
        Accounts(
            (Guid.NewGuid(), SourceKind.Imap, false, UnknownExceptionName),
            (Guid.NewGuid(), SourceKind.Slack, false, SourceAccountErrors.SlackUnavailable),
            (device, SourceKind.WhatsApp, false, SourceAccountErrors.HelperCrashing));

        var found = await DetectAsync();

        var condition = found.Single();
        condition.Kind.ShouldBe(OwnerNotificationKind.FetchFailing);
        condition.SubjectKey.ShouldBe($"fetch:{device:N}");
    }

    [TestCase(nameof(MailboxLoginRejectedException))]
    [TestCase(nameof(CryptographicException))]
    public async Task The_exception_names_a_credential_failure_writes_are_sign_in_lost(string error)
    {
        var account = Guid.NewGuid();
        Accounts((account, SourceKind.Imap, false, error));

        var condition = (await DetectAsync()).Single();

        condition.Kind.ShouldBe(OwnerNotificationKind.SignInLost);
        condition.SubjectKey.ShouldBe($"signin:{account:N}");
        condition.DueAfter.ShouldBe(TimeSpan.Zero);
    }

    [Test]
    public async Task The_tls_authentication_exception_is_no_sign_in_lost()
    {
        Accounts((Guid.NewGuid(), SourceKind.Imap, false, nameof(AuthenticationException)));

        (await DetectAsync()).Single().Kind.ShouldBe(OwnerNotificationKind.FetchFailing);
    }

    [Test]
    public void The_sign_in_error_type_names_are_the_exceptions_of_the_credential_path()
    {
        OwnerNotificationRules.SignInLostErrorTypeNames.ShouldBe(
            [nameof(MailboxLoginRejectedException), nameof(CryptographicException)], ignoreOrder: true);
    }

    [Test]
    public async Task A_stale_error_after_a_laptop_sleep_is_no_condition()
    {
        AccountsSynced((Guid.NewGuid(), SourceKind.Imap, false, UnknownExceptionName, _now.AddMinutes(-OwnerNotificationRules.FetchEvidenceMaxAgeMinutes - 1)));

        (await DetectAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_fresh_error_is_fetch_failing_and_exactly_the_maximum_age_still_counts()
    {
        var account = Guid.NewGuid();
        AccountsSynced((account, SourceKind.Imap, false, UnknownExceptionName, _now.AddMinutes(-OwnerNotificationRules.FetchEvidenceMaxAgeMinutes)));

        (await DetectAsync()).Single().SubjectKey.ShouldBe($"fetch:{account:N}");
    }

    [Test]
    public async Task An_error_of_an_account_never_read_is_no_condition()
    {
        AccountsSynced((Guid.NewGuid(), SourceKind.Slack, false, SourceAccountErrors.SlackUnavailable, null));

        (await DetectAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_linked_device_error_needs_no_fresh_sync()
    {
        var device = Guid.NewGuid();
        AccountsSynced((device, SourceKind.WhatsApp, false, SourceAccountErrors.HelperCrashing, null));

        (await DetectAsync()).Single().SubjectKey.ShouldBe($"fetch:{device:N}");
    }

    [Test]
    public async Task A_stale_sign_in_lost_still_counts()
    {
        AccountsSynced((Guid.NewGuid(), SourceKind.Imap, true, null, _now.AddDays(-2)));

        (await DetectAsync()).Single().Kind.ShouldBe(OwnerNotificationKind.SignInLost);
    }

    [TestCase(15, 3 * 60, 45)]
    [TestCase(240, 8 * 60, 495)]
    [TestCase(60, 3 * 60, 135)]
    [TestCase(90, 3 * 60, 195)]
    [TestCase(1440, 2880, 2895)]
    public async Task The_due_time_and_the_evidence_window_follow_the_interval(int interval, int dueMinutes, int evidenceMinutes)
    {
        _interval = interval;
        var account = Guid.NewGuid();
        AccountsSynced(
            (account, SourceKind.Imap, false, UnknownExceptionName, _now.AddMinutes(-evidenceMinutes)),
            (Guid.NewGuid(), SourceKind.Telegram, false, UnknownExceptionName, _now.AddMinutes(-evidenceMinutes - 1)));
        PassEnded(PipelinePassOutcome.Failed);

        var found = await DetectAsync();

        found.Count.ShouldBe(2);
        found.ShouldAllBe(condition => condition.Kind == OwnerNotificationKind.FetchFailing);
        found.ShouldAllBe(condition => condition.DueAfter == TimeSpan.FromMinutes(dueMinutes));
        found.ShouldContain(condition => condition.SubjectKey == $"fetch:{account:N}");
        found.ShouldContain(condition => condition.SubjectKey == "fetch:pass");
    }

    [TestCase(15)]
    [TestCase(240)]
    [TestCase(1440)]
    public async Task A_linked_device_error_is_due_after_the_flat_floor_whatever_the_interval(int interval)
    {
        _interval = interval;
        var device = Guid.NewGuid();
        AccountsSynced((device, SourceKind.WhatsApp, false, SourceAccountErrors.HelperCrashing, null));

        var found = await DetectAsync();

        found.Single().SubjectKey.ShouldBe($"fetch:{device:N}");
        found.Single().DueAfter.ShouldBe(TimeSpan.FromHours(OwnerNotificationRules.FetchFailureHours));
    }

    [Test]
    public async Task A_linked_device_error_is_due_after_the_flat_floor_while_a_pass_read_account_and_the_failed_pass_wait_for_the_interval()
    {
        _interval = SlowInterval;
        var account = Guid.NewGuid();
        var device = Guid.NewGuid();
        AccountsSynced(
            (account, SourceKind.Imap, false, UnknownExceptionName, _now),
            (device, SourceKind.WhatsApp, false, SourceAccountErrors.HelperCrashing, null));
        PassEnded(PipelinePassOutcome.Failed);

        var found = await DetectAsync();

        var slow = TimeSpan.FromMinutes(OwnerNotificationRules.FetchFailureIntervalFactor * SlowInterval);
        found.Single(condition => condition.SubjectKey == $"fetch:{device:N}").DueAfter
            .ShouldBe(TimeSpan.FromHours(OwnerNotificationRules.FetchFailureHours));
        found.Single(condition => condition.SubjectKey == $"fetch:{account:N}").DueAfter.ShouldBe(slow);
        found.Single(condition => condition.SubjectKey == "fetch:pass").DueAfter.ShouldBe(slow);
    }

    [Test]
    public async Task The_floor_values_are_the_constants_at_the_default_interval()
    {
        var account = Guid.NewGuid();
        AccountsSynced((account, SourceKind.Imap, false, UnknownExceptionName, _now.AddMinutes(-OwnerNotificationRules.FetchEvidenceMaxAgeMinutes)));

        var found = await DetectAsync();

        found.Single().DueAfter.ShouldBe(TimeSpan.FromHours(OwnerNotificationRules.FetchFailureHours));
    }

    [Test]
    public async Task A_slow_interval_keeps_an_error_older_than_the_default_window_as_evidence()
    {
        _interval = SlowInterval;
        var account = Guid.NewGuid();
        AccountsSynced((account, SourceKind.Imap, false, UnknownExceptionName, _now.AddMinutes(-300)));

        (await DetectAsync()).Single().SubjectKey.ShouldBe($"fetch:{account:N}");
    }

    [Test]
    public async Task Polling_switched_off_by_the_server_ignores_pass_read_account_errors_but_not_linked_devices()
    {
        _disabledByServer = true;
        var device = Guid.NewGuid();
        Accounts(
            (Guid.NewGuid(), SourceKind.Imap, false, UnknownExceptionName),
            (device, SourceKind.Signal, false, SourceAccountErrors.HelperCrashing));
        PassEnded(PipelinePassOutcome.Failed);

        var found = await DetectAsync();

        found.Single().SubjectKey.ShouldBe($"fetch:{device:N}");
    }

    [Test]
    public async Task Polling_switched_off_by_the_owner_ignores_pass_read_account_errors_but_not_linked_devices()
    {
        _ownerPolling = false;
        _interval = SlowInterval;
        var device = Guid.NewGuid();
        Accounts(
            (Guid.NewGuid(), SourceKind.Slack, false, SourceAccountErrors.SlackUnavailable),
            (device, SourceKind.WhatsApp, false, SourceAccountErrors.HelperCrashing));
        PassEnded(PipelinePassOutcome.Failed);

        var found = await DetectAsync();

        var condition = found.Single();
        condition.SubjectKey.ShouldBe($"fetch:{device:N}");
        condition.DueAfter.ShouldBe(TimeSpan.FromHours(OwnerNotificationRules.FetchFailureHours));
    }

    [Test]
    public async Task The_polling_state_is_read_once_per_detection_through_the_provider()
    {
        await DetectAsync();

        await _schedule.Received(1).GetAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_polling_state_that_cannot_be_read_fails_the_detection()
    {
        _schedule.GetAsync(default).ThrowsAsyncForAnyArgs(new InvalidOperationException());

        await Should.ThrowAsync<InvalidOperationException>(DetectAsync());
    }

    [Test]
    public async Task A_used_up_budget_is_one_condition_per_day()
    {
        _usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(Budget);

        var today = (await DetectAsync()).Single();
        _now = _now.AddDays(1);
        var tomorrow = (await DetectAsync()).Single();

        today.Kind.ShouldBe(OwnerNotificationKind.BudgetUsedUp);
        today.SubjectKey.ShouldBe("budget:20261203");
        today.DueAfter.ShouldBe(TimeSpan.Zero);
        tomorrow.SubjectKey.ShouldBe("budget:20261204");
    }

    [Test]
    public async Task A_budget_not_yet_used_up_is_no_condition()
    {
        _usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(Budget - 1);

        (await DetectAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Budget_zero_is_no_condition()
    {
        _budget = 0;
        _usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(0);

        (await DetectAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Unwritten_tokens_count_towards_the_budget()
    {
        _usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(Budget - 10);
        _breaker.RecordFailedWrite(DateOnly.FromDateTime(_now), 6, 4);

        var found = await DetectAsync();

        found.Single().Kind.ShouldBe(OwnerNotificationKind.BudgetUsedUp);
    }

    [Test]
    public async Task Unwritten_tokens_of_another_day_do_not_count()
    {
        _usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(Budget - 10);
        _breaker.RecordFailedWrite(DateOnly.FromDateTime(_now).AddDays(-1), Budget, Budget);

        (await DetectAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_failed_last_pass_is_fetch_failing_pass_while_polling_is_on()
    {
        PassEnded(PipelinePassOutcome.Failed);

        var found = await DetectAsync();

        var condition = found.Single();
        condition.Kind.ShouldBe(OwnerNotificationKind.FetchFailing);
        condition.SubjectKey.ShouldBe("fetch:pass");
        condition.DueAfter.ShouldBe(TimeSpan.FromHours(OwnerNotificationRules.FetchFailureHours));
    }

    [Test]
    public async Task A_failed_last_pass_is_no_condition_with_polling_off()
    {
        _ownerPolling = false;
        PassEnded(PipelinePassOutcome.Failed);

        (await DetectAsync()).ShouldBeEmpty();
    }

    [TestCase(PipelinePassOutcome.Completed)]
    [TestCase(PipelinePassOutcome.Cancelled)]
    public async Task A_completed_or_cancelled_last_pass_is_no_condition(PipelinePassOutcome outcome)
    {
        PassEnded(outcome);

        (await DetectAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task No_condition_carries_a_name_text_or_error_code()
    {
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs([new OpenNoteDeadline(Guid.NewGuid(), new DateOnly(2026, 12, 4))]);
        Accounts(
            (Guid.NewGuid(), SourceKind.Imap, true, null),
            (Guid.NewGuid(), SourceKind.Slack, false, SourceAccountErrors.SlackUnavailable),
            (Guid.NewGuid(), SourceKind.Telegram, false, UnknownExceptionName));
        _usage.GetTotalTokensAsync(default, default).ReturnsForAnyArgs(Budget);
        PassEnded(PipelinePassOutcome.Failed);

        var found = await DetectAsync();

        found.Count.ShouldBe(6);
        found.ShouldAllBe(condition => Regex.IsMatch(condition.SubjectKey, KeyShape));
        found.Select(condition => condition.SubjectKey).ShouldBeUnique();
        found.ShouldNotContain(condition => condition.SubjectKey.Contains(SourceAccountErrors.SlackUnavailable, StringComparison.OrdinalIgnoreCase));
        found.ShouldNotContain(condition => condition.SubjectKey.Contains(UnknownExceptionName, StringComparison.OrdinalIgnoreCase));
        typeof(OwnerNotificationCondition).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(property => property.Name)
            .ShouldBe([nameof(OwnerNotificationCondition.Kind), nameof(OwnerNotificationCondition.SubjectKey), nameof(OwnerNotificationCondition.DueAfter)],
                ignoreOrder: true);
    }

    private enum Classification
    {
        SignInLost,
        FetchFailing,
        Ignored,
    }

    private static readonly Dictionary<string, Classification> ClassificationOfAccountErrors = new()
    {
        [SourceAccountErrors.SignInRequired] = Classification.SignInLost,
        [SourceAccountErrors.SignInNotConfigured] = Classification.FetchFailing,
        [SourceAccountErrors.SignInServiceUnreachable] = Classification.FetchFailing,
        [SourceAccountErrors.SignInAppRejected] = Classification.FetchFailing,
        [SourceAccountErrors.SlackRateLimited] = Classification.Ignored,
        [SourceAccountErrors.SlackMissingScope] = Classification.Ignored,
        [SourceAccountErrors.SlackSearchUnavailable] = Classification.Ignored,
        [SourceAccountErrors.SlackUnavailable] = Classification.FetchFailing,
        [SourceAccountErrors.TelegramFloodWait] = Classification.FetchFailing,
        [SourceAccountErrors.TelegramUnreachable] = Classification.FetchFailing,
        [SourceAccountErrors.TelegramTimeLimit] = Classification.Ignored,
        [SourceAccountErrors.TelegramMethodRefused] = Classification.FetchFailing,
        [SourceAccountErrors.TelegramListIncomplete] = Classification.Ignored,
        [SourceAccountErrors.MastodonRateLimited] = Classification.FetchFailing,
        [SourceAccountErrors.MastodonUnavailable] = Classification.FetchFailing,
        [SourceAccountErrors.MastodonTimeLimit] = Classification.Ignored,
        [SourceAccountErrors.MastodonItemTooLarge] = Classification.FetchFailing,
        [SourceAccountErrors.HackerNewsUnavailable] = Classification.FetchFailing,
        [SourceAccountErrors.HackerNewsTimeLimit] = Classification.Ignored,
        [SourceAccountErrors.HackerNewsUserGone] = Classification.FetchFailing,
        [SourceAccountErrors.DiscourseUnavailable] = Classification.FetchFailing,
        [SourceAccountErrors.DiscourseRateLimited] = Classification.FetchFailing,
        [SourceAccountErrors.DiscourseTimeLimit] = Classification.Ignored,
        [SourceAccountErrors.MisskeyUnavailable] = Classification.FetchFailing,
        [SourceAccountErrors.MisskeyRateLimited] = Classification.FetchFailing,
        [SourceAccountErrors.MisskeyTimeLimit] = Classification.Ignored,
        [SourceAccountErrors.UnsupportedSourceKind] = Classification.FetchFailing,
        [SourceAccountErrors.MailSkippedAfterFailedPasses] = Classification.FetchFailing,
        [SourceAccountErrors.HelperMissing] = Classification.FetchFailing,
        [SourceAccountErrors.HelperRejected] = Classification.FetchFailing,
        [SourceAccountErrors.HelperCrashing] = Classification.FetchFailing,
        [SourceAccountErrors.HelperOutdated] = Classification.FetchFailing,
        [SourceAccountErrors.NetworkTemporaryBan] = Classification.FetchFailing,
        [SourceAccountErrors.DeviceKeysInUse] = Classification.FetchFailing,
        [SourceAccountErrors.PrimaryDeviceIdle] = Classification.Ignored,
        [SourceAccountErrors.NetworkUnreachable] = Classification.FetchFailing,
    };

    [Test]
    public void Every_account_error_code_is_classified_in_this_table()
    {
        var codes = typeof(SourceAccountErrors)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();

        codes.ShouldBe(ClassificationOfAccountErrors.Keys, ignoreOrder: true);
    }

    [Test]
    public async Task Every_account_error_code_is_classified_as_the_table_says()
    {
        foreach (var (code, expected) in ClassificationOfAccountErrors)
        {
            Accounts((Guid.NewGuid(), SourceKind.Imap, false, code));

            var found = await DetectAsync();

            Classify(found).ShouldBe(expected, code);
        }
    }

    [Test]
    public async Task The_credential_errors_a_pass_writes_are_classified()
    {
        var expected = new Dictionary<MailboxCredentialStatus, Classification>
        {
            [MailboxCredentialStatus.Unreadable] = Classification.SignInLost,
            [MailboxCredentialStatus.SignInRequired] = Classification.SignInLost,
            [MailboxCredentialStatus.SignInNotConfigured] = Classification.FetchFailing,
            [MailboxCredentialStatus.SignInServiceUnreachable] = Classification.FetchFailing,
            [MailboxCredentialStatus.SignInAppRejected] = Classification.FetchFailing,
        };
        Enum.GetValues<MailboxCredentialStatus>()
            .Where(status => status != MailboxCredentialStatus.Resolved)
            .ShouldAllBe(status => expected.ContainsKey(status));

        foreach (var (status, classification) in expected)
        {
            Accounts((Guid.NewGuid(), SourceKind.Imap, false, CredentialErrors.For(status)));

            Classify(await DetectAsync()).ShouldBe(classification, status.ToString());
        }
    }

    private static Classification Classify(IReadOnlyList<OwnerNotificationCondition> found) =>
        found.Count == 0
            ? Classification.Ignored
            : found.Single().Kind == OwnerNotificationKind.SignInLost ? Classification.SignInLost : Classification.FetchFailing;

    private void Accounts(params (Guid AccountId, SourceKind Kind, bool NeedsSignIn, string? LastError)[] accounts) =>
        AccountsSynced(accounts.Select(account => (account.AccountId, account.Kind, account.NeedsSignIn, account.LastError, (DateTime?)_now.AddMinutes(-1))).ToArray());

    private void AccountsSynced(params (Guid AccountId, SourceKind Kind, bool NeedsSignIn, string? LastError, DateTime? LastSyncUtc)[] accounts) =>
        _source.ListEnabledAccountStatesAsync(default).ReturnsForAnyArgs(
            (IReadOnlyList<EnabledAccountState>)accounts.Select(account => new EnabledAccountState(account.AccountId, account.Kind, account.NeedsSignIn, account.LastError, account.LastSyncUtc)).ToList());

    private void PassEnded(PipelinePassOutcome outcome) =>
        _status.Snapshot().Returns(new PipelineStatusSnapshot(null, new PipelineLastPass(_now.AddMinutes(-5), _now.AddMinutes(-4), outcome, null)));

    private async Task<IReadOnlyList<OwnerNotificationCondition>> DetectAsync()
    {
        var settings = new FixedDistillSettingsProvider(new EffectiveDistillSettings("en", _budget, StartGreetingMode.Model));
        var detector = new OwnerNotificationDetector(
            _source, new FixedClock(_now), _schedule, _usage, settings, _breaker, _status);
        return await detector.DetectAsync(CancellationToken.None);
    }
}
