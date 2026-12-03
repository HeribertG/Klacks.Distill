// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The audit of the assistant's actions against the guarded test database (<c>distill_test</c>): a row keeps its kind, origin, outcome,
/// ids and values; reads never return a row older than the retention time and the sweep deletes exactly those; an entry is marked
/// undone once, so a second undo of the same entry stores nothing.
/// </summary>
[TestFixture]
public class AssistantActionLogRepositoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(AssistantActionDefaults.AuditRetentionDays);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_row_keeps_its_kind_origin_outcome_ids_and_values()
    {
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var entry = Entry(Now.UtcDateTime, AssistantActionKind.NotesDone, ids, "false", "true");
        await AddAsync(entry);

        await using var context = TestDatabase.CreateContext();
        var read = (await NewRepository(context).FindAsync(entry.Id, CancellationToken.None)).ShouldNotBeNull();

        read.Kind.ShouldBe(AssistantActionKind.NotesDone);
        read.Origin.ShouldBe(AssistantActionOrigin.ConfirmIcon);
        read.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        read.TargetCount.ShouldBe((short)2);
        read.TargetIds.ShouldBe(ids);
        read.BeforeValue.ShouldBe("true");
        read.AfterValue.ShouldBe("false");
        read.UndoneBy.ShouldBeNull();
    }

    [Test]
    public async Task Reads_skip_and_the_sweep_deletes_exactly_the_rows_older_than_the_retention_time()
    {
        var old = Entry(Now.UtcDateTime - Retention - TimeSpan.FromMinutes(1));
        var boundary = Entry(Now.UtcDateTime - Retention);
        var young = Entry(Now.UtcDateTime - Retention + TimeSpan.FromMinutes(1));
        await AddAsync(old);
        await AddAsync(boundary);
        await AddAsync(young);

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = NewRepository(context);
            (await repository.FindAsync(old.Id, CancellationToken.None)).ShouldBeNull();
            (await repository.ListAsync(10, CancellationToken.None)).Select(entry => entry.Id).ShouldBe([young.Id]);
            (await repository.DeleteExpiredAsync(CancellationToken.None)).ShouldBe(2);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.AssistantActionLog.AsNoTracking().Select(entry => entry.Id).ToListAsync()).ShouldBe([young.Id]);
    }

    [Test]
    public async Task An_entry_is_undone_once_and_a_second_undo_stores_nothing()
    {
        var entry = Entry(Now.UtcDateTime);
        await AddAsync(entry);
        var first = Entry(Now.UtcDateTime, origin: AssistantActionOrigin.Undo);
        var second = Entry(Now.UtcDateTime, origin: AssistantActionOrigin.Undo);

        await using (var context = TestDatabase.CreateContext())
        {
            (await NewRepository(context).AddUndoAsync(entry.Id, first, CancellationToken.None)).ShouldBeTrue();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await NewRepository(context).AddUndoAsync(entry.Id, second, CancellationToken.None)).ShouldBeFalse();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.AssistantActionLog.AsNoTracking().SingleAsync(row => row.Id == entry.Id)).UndoneBy.ShouldBe(first.Id);
        (await check.AssistantActionLog.CountAsync()).ShouldBe(2);
    }

    private static async Task AddAsync(AssistantActionLogEntry entry)
    {
        await using var context = TestDatabase.CreateContext();
        await NewRepository(context).AddAsync(entry, CancellationToken.None);
    }

    private static AssistantActionLogRepository NewRepository(DistillDbContext context) => new(context, new ManualTimeProvider(Now));

    private static AssistantActionLogEntry Entry(
        DateTime createdUtc,
        AssistantActionKind kind = AssistantActionKind.DailyTokenLimit,
        Guid[]? ids = null,
        string? after = "5000",
        string? before = "40000",
        AssistantActionOrigin origin = AssistantActionOrigin.ConfirmIcon) =>
        new()
        {
            Id = Guid.NewGuid(),
            CreatedUtc = createdUtc,
            Kind = kind,
            Origin = origin,
            Outcome = AssistantActionOutcome.Executed,
            TargetCount = (short)(ids?.Length ?? 0),
            TargetIds = ids ?? [],
            BeforeValue = before,
            AfterValue = after,
        };
}
