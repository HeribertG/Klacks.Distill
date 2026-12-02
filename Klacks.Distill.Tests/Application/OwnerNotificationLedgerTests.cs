// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The reconcile step of the event ledger against an in-memory ledger: a new condition becomes one pending row, a known one changes
/// nothing (its first-seen time stays), a gone one resolves its row even if it was never sent, a returning one is a new row, a
/// reported row is not reported again, duplicates in one tick give one row, and old resolved rows are deleted.
/// </summary>
[TestFixture]
public class OwnerNotificationLedgerTests
{
    private const string DeadlineKey = "deadline:0123456789abcdef0123456789abcdef:20261204";
    private const string FetchKey = "fetch:pass";
    private const int RetentionDays = 30;

    private static readonly DateTime Now = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan ThreeHours = TimeSpan.FromHours(3);

    private InMemoryOwnerNotificationEventRepository _events = null!;
    private OwnerNotificationLedger _ledger = null!;

    [SetUp]
    public void SetUp()
    {
        _events = new InMemoryOwnerNotificationEventRepository();
        _ledger = new OwnerNotificationLedger(_events, NullLogger<OwnerNotificationLedger>.Instance);
    }

    [Test]
    public async Task A_gone_condition_is_resolved_before_a_new_one_is_added()
    {
        _events.Rows.Add(new OwnerNotificationEvent
        {
            Id = Guid.NewGuid(), Kind = OwnerNotificationKind.FetchFailing, SubjectKey = FetchKey, ConditionSinceUtc = Now.AddHours(-4), DueUtc = Now.AddHours(-1),
        });

        await _ledger.ReconcileAsync([Condition(OwnerNotificationKind.DeadlineSoon, DeadlineKey)], Now, CancellationToken.None);

        _events.Calls.ShouldBe([nameof(IOwnerNotificationEventRepository.ResolveAsync), nameof(IOwnerNotificationEventRepository.AddAsync)]);
    }

    [Test]
    public async Task A_new_condition_creates_one_pending_row()
    {
        await _ledger.ReconcileAsync([Condition(OwnerNotificationKind.DeadlineSoon, DeadlineKey)], Now, CancellationToken.None);

        var row = _events.Rows.Single();
        row.Id.ShouldNotBe(Guid.Empty);
        row.Kind.ShouldBe(OwnerNotificationKind.DeadlineSoon);
        row.SubjectKey.ShouldBe(DeadlineKey);
        row.ConditionSinceUtc.ShouldBe(Now);
        row.DueUtc.ShouldBe(Now);
        row.ReportedUtc.ShouldBeNull();
        row.ResolvedUtc.ShouldBeNull();
    }

    [Test]
    public async Task The_same_condition_on_the_next_tick_creates_nothing_and_keeps_the_first_seen_time()
    {
        var condition = Condition(OwnerNotificationKind.DeadlineSoon, DeadlineKey);
        await _ledger.ReconcileAsync([condition], Now, CancellationToken.None);
        var first = _events.Rows.Single();

        await _ledger.ReconcileAsync([condition], Now.AddMinutes(1), CancellationToken.None);

        _events.Rows.Count.ShouldBe(1);
        _events.Rows.Single().ShouldBeSameAs(first);
        first.ConditionSinceUtc.ShouldBe(Now);
        _events.AddCalls.ShouldBe(1);
    }

    [Test]
    public async Task A_fetch_failure_becomes_due_only_after_three_hours()
    {
        var condition = Condition(OwnerNotificationKind.FetchFailing, FetchKey, ThreeHours);

        await _ledger.ReconcileAsync([condition], Now, CancellationToken.None);
        await _ledger.ReconcileAsync([condition], Now.AddHours(2), CancellationToken.None);

        var row = _events.Rows.Single();
        row.ConditionSinceUtc.ShouldBe(Now);
        row.DueUtc.ShouldBe(Now.AddHours(OwnerNotificationRules.FetchFailureHours));
    }

    [Test]
    public async Task A_condition_that_goes_away_resolves_its_row_even_if_never_sent()
    {
        await _ledger.ReconcileAsync([Condition(OwnerNotificationKind.SignInLost, "signin:1")], Now, CancellationToken.None);

        await _ledger.ReconcileAsync([], Now.AddMinutes(5), CancellationToken.None);

        var row = _events.Rows.Single();
        row.ResolvedUtc.ShouldBe(Now.AddMinutes(5));
        row.ReportedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_returning_condition_after_resolution_is_a_new_row()
    {
        var condition = Condition(OwnerNotificationKind.SignInLost, "signin:1");
        await _ledger.ReconcileAsync([condition], Now, CancellationToken.None);
        await _ledger.ReconcileAsync([], Now.AddMinutes(1), CancellationToken.None);

        await _ledger.ReconcileAsync([condition], Now.AddMinutes(2), CancellationToken.None);

        _events.Rows.Count.ShouldBe(2);
        var open = _events.Rows.Single(row => row.ResolvedUtc is null);
        open.ConditionSinceUtc.ShouldBe(Now.AddMinutes(2));
        open.ReportedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_reported_row_is_not_reported_again_while_open_and_resolves_when_the_condition_goes()
    {
        var condition = Condition(OwnerNotificationKind.BudgetUsedUp, "budget:20261203");
        await _ledger.ReconcileAsync([condition], Now, CancellationToken.None);
        var row = _events.Rows.Single();
        row.ReportedUtc = Now.AddMinutes(1);

        await _ledger.ReconcileAsync([condition], Now.AddMinutes(2), CancellationToken.None);

        _events.Rows.Count.ShouldBe(1);
        row.ReportedUtc.ShouldBe(Now.AddMinutes(1));
        row.ResolvedUtc.ShouldBeNull();

        await _ledger.ReconcileAsync([], Now.AddMinutes(3), CancellationToken.None);

        row.ResolvedUtc.ShouldBe(Now.AddMinutes(3));
        row.ReportedUtc.ShouldBe(Now.AddMinutes(1));
    }

    [Test]
    public async Task Thirty_day_old_resolved_rows_are_deleted_and_open_ones_stay()
    {
        var old = Row(OwnerNotificationKind.SignInLost, "signin:old", resolvedUtc: Now.AddDays(-RetentionDays).AddSeconds(-1));
        var recent = Row(OwnerNotificationKind.SignInLost, "signin:recent", resolvedUtc: Now.AddDays(-RetentionDays).AddSeconds(1));
        var open = Row(OwnerNotificationKind.DeadlineSoon, "deadline:open", resolvedUtc: null);
        _events.Rows.AddRange([old, recent, open]);

        await _ledger.ReconcileAsync([Condition(OwnerNotificationKind.DeadlineSoon, "deadline:open")], Now, CancellationToken.None);

        _events.LastDeleteCutoffUtc.ShouldBe(Now.AddDays(-OwnerNotificationRules.EventRetentionDays));
        _events.Rows.ShouldBe([recent, open], ignoreOrder: true);
    }

    [Test]
    public async Task Two_conditions_with_the_same_key_in_one_tick_give_one_row()
    {
        var condition = Condition(OwnerNotificationKind.FetchFailing, FetchKey, ThreeHours);

        await _ledger.ReconcileAsync([condition, condition with { }], Now, CancellationToken.None);

        _events.Rows.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_same_key_under_two_kinds_gives_two_rows()
    {
        await _ledger.ReconcileAsync(
            [Condition(OwnerNotificationKind.SignInLost, "x:1"), Condition(OwnerNotificationKind.FetchFailing, "x:1")], Now, CancellationToken.None);

        _events.Rows.Select(row => row.Kind).ShouldBe([OwnerNotificationKind.SignInLost, OwnerNotificationKind.FetchFailing], ignoreOrder: true);
    }

    [Test]
    public async Task Nothing_to_do_makes_no_write_except_the_cleanup()
    {
        await _ledger.ReconcileAsync([], Now, CancellationToken.None);

        _events.AddCalls.ShouldBe(0);
        _events.ResolveCalls.ShouldBe(0);
        _events.LastDeleteCutoffUtc.ShouldNotBeNull();
    }

    private static OwnerNotificationCondition Condition(OwnerNotificationKind kind, string key, TimeSpan? dueAfter = null) =>
        new(kind, key, dueAfter ?? TimeSpan.Zero);

    private static OwnerNotificationEvent Row(OwnerNotificationKind kind, string key, DateTime? resolvedUtc) => new()
    {
        Id = Guid.NewGuid(), Kind = kind, SubjectKey = key, ConditionSinceUtc = Now.AddDays(-RetentionDays * 2), DueUtc = Now.AddDays(-RetentionDays * 2),
        ResolvedUtc = resolvedUtc,
    };
}
