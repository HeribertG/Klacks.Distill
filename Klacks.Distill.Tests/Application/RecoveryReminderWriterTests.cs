// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The reminders of the recovery way: nothing in the first 24 hours, one reminder after 24 hours, one more two hours before the wait
/// ends, never one twice and none after the end; when both are due at once only the last one is written; a cancelled change is gone and
/// never reminded; a reminder whose write fails leaves no mark and is written at the next run. Each reminder is a row of the sign-in log
/// with the outcome reminder and the end of the wait.
/// </summary>
[TestFixture]
public class RecoveryReminderWriterTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    private InMemoryOwnerSessionRepository _sessions = null!;
    private InMemoryPendingSecurityChangeRepository _pending = null!;
    private InMemorySignInEventRepository _events = null!;
    private ManualTimeProvider _time = null!;
    private RecoveryReminderWriter _writer = null!;

    [SetUp]
    public void SetUp()
    {
        _sessions = new InMemoryOwnerSessionRepository();
        _events = new InMemorySignInEventRepository();
        _pending = new InMemoryPendingSecurityChangeRepository(_sessions, _events);
        _time = new ManualTimeProvider(Start);
        _writer = new RecoveryReminderWriter(
            _pending,
            new SignInEventRecorder(_events, _time, NullLogger<SignInEventRecorder>.Instance),
            _time,
            NullLogger<RecoveryReminderWriter>.Instance);
    }

    [Test]
    public async Task A_waiting_change_is_reminded_after_24_hours_and_two_hours_before_its_end_once_each()
    {
        var change = Waiting(SignInEventKind.PasswordChange);

        (await WriteAfterAsync(TimeSpan.FromHours(RecoveryRestrictionDefaults.FirstReminderHours) - TimeSpan.FromMinutes(1))).ShouldBe(0);
        (await WriteAfterAsync(TimeSpan.FromMinutes(1))).ShouldBe(1);
        (await WriteAfterAsync(TimeSpan.FromHours(1))).ShouldBe(0);
        var untilLast = change.EffectiveUtc.AddHours(-RecoveryRestrictionDefaults.LastReminderHoursBefore) - _time.GetUtcNow().UtcDateTime;
        (await WriteAfterAsync(untilLast)).ShouldBe(1);
        (await WriteAfterAsync(TimeSpan.FromHours(RecoveryRestrictionDefaults.LastReminderHoursBefore))).ShouldBe(0);

        _events.Rows.Count.ShouldBe(2);
        _events.Rows.ShouldAllBe(row => row.Kind == SignInEventKind.PasswordChange && row.Outcome == SignInEventOutcome.Reminder
            && row.EffectiveUtc == change.EffectiveUtc && row.Method == null && row.SessionId == null);
    }

    [Test]
    public async Task When_both_reminders_are_due_at_once_only_the_last_one_is_written()
    {
        Waiting(SignInEventKind.PasskeyAdded);

        (await WriteAfterAsync(TimeSpan.FromHours(RecoveryRestrictionDefaults.WaitHours - 1))).ShouldBe(1);
        (await WriteAfterAsync(TimeSpan.FromMinutes(1))).ShouldBe(0);
        _pending.Rows.Single().RemindersSent.ShouldBe(RecoveryRestrictionDefaults.LastReminderStage);
    }

    [Test]
    public async Task A_cancelled_change_is_never_reminded()
    {
        Waiting(SignInEventKind.RecoveryCodesRenewed);
        await _pending.CancelAllAsync(Start.UtcDateTime, null, CancellationToken.None);

        (await WriteAfterAsync(TimeSpan.FromHours(RecoveryRestrictionDefaults.FirstReminderHours))).ShouldBe(0);
        _events.Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task A_reminder_whose_write_fails_is_not_marked_and_is_written_at_the_next_run()
    {
        var change = Waiting(SignInEventKind.PasswordChange);
        _pending.FailReminderWrites = true;

        (await WriteAfterAsync(TimeSpan.FromHours(RecoveryRestrictionDefaults.FirstReminderHours))).ShouldBe(0);
        change.RemindersSent.ShouldBe((short)0);
        _events.Rows.ShouldBeEmpty();

        _pending.FailReminderWrites = false;
        (await WriteAfterAsync(TimeSpan.FromMinutes(1))).ShouldBe(1);
        change.RemindersSent.ShouldBe(RecoveryRestrictionDefaults.FirstReminderStage);
        _events.Rows.ShouldHaveSingleItem().Outcome.ShouldBe(SignInEventOutcome.Reminder);
    }

    private PendingSecurityChange Waiting(SignInEventKind kind)
    {
        var change = new PendingSecurityChange
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Kind = kind,
            TargetId = Guid.NewGuid(),
            RequestedUtc = Start.UtcDateTime,
            EffectiveUtc = Start.UtcDateTime.AddHours(RecoveryRestrictionDefaults.WaitHours),
        };
        _pending.Rows.Add(change);
        return change;
    }

    private Task<int> WriteAfterAsync(TimeSpan by)
    {
        _time.Advance(by);
        return _writer.WriteDueAsync(CancellationToken.None);
    }
}
