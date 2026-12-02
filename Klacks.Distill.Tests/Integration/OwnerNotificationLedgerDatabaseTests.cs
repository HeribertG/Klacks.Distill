// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The ledger over the real repository and database: a condition seen again is not a second open row (the unique index would refuse
/// it), a resolved one that returns is a new row, and resolved rows past the retention are deleted.
/// </summary>
[TestFixture]
public class OwnerNotificationLedgerDatabaseTests
{
    private const string Key = "signin:0123456789abcdef0123456789abcdef";
    private const int RetentionDays = 30;

    private static readonly DateTime Now = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);
    private static readonly OwnerNotificationCondition Condition = new(OwnerNotificationKind.SignInLost, Key, TimeSpan.Zero);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_condition_seen_twice_is_one_open_row_and_a_returning_one_is_a_new_row()
    {
        await ReconcileAsync([Condition], Now);
        await ReconcileAsync([Condition], Now.AddMinutes(1));
        (await RowsAsync()).Count.ShouldBe(1);

        await ReconcileAsync([], Now.AddMinutes(2));
        await ReconcileAsync([Condition], Now.AddMinutes(3));

        var rows = await RowsAsync();
        rows.Count.ShouldBe(2);
        rows.Count(row => row.ResolvedUtc is null).ShouldBe(1);
        rows.Single(row => row.ResolvedUtc is not null).ResolvedUtc.ShouldBe(Now.AddMinutes(2));
    }

    [Test]
    public async Task Resolved_rows_past_the_retention_are_deleted()
    {
        await ReconcileAsync([Condition], Now);
        await ReconcileAsync([], Now.AddMinutes(1));

        await ReconcileAsync([], Now.AddDays(RetentionDays).AddMinutes(2));

        (await RowsAsync()).ShouldBeEmpty();
    }

    private static async Task ReconcileAsync(IReadOnlyList<OwnerNotificationCondition> conditions, DateTime nowUtc)
    {
        await using var context = TestDatabase.CreateContext();
        var events = new OwnerNotificationEventRepository(context, new ManualTimeProvider(new DateTimeOffset(nowUtc, TimeSpan.Zero)));
        await new OwnerNotificationLedger(events, NullLogger<OwnerNotificationLedger>.Instance)
            .ReconcileAsync(conditions, nowUtc, CancellationToken.None);
    }

    private static async Task<List<OwnerNotificationEvent>> RowsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerNotificationEvents.AsNoTracking().ToListAsync();
    }
}
