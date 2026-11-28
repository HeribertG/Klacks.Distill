// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The owner's facts on notes: idempotent writes that keep the first time, writes that touch only their own column (also while a
/// pass writes the read state of the same row), unknown notes, and the counts by state under the list filters.
/// </summary>
[TestFixture]
public class NoteStateRepositoryTests
{
    private const int LockWaitTimeoutSeconds = 10;
    private const int LockPollMilliseconds = 50;
    private const string UpdateKeyword = "UPDATE";

    private static readonly DateTime Marked = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Seen = new(2026, 11, 28, 7, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TestCase(NoteFact.Done)]
    [TestCase(NoteFact.KeptOpen)]
    public async Task Setting_a_fact_twice_keeps_the_first_time(NoteFact fact)
    {
        var messageRefId = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());

        (await SetAsync(messageRefId, fact, Marked)).ShouldBeTrue();
        (await SetAsync(messageRefId, fact, Later)).ShouldBeTrue();

        var note = await StoredAsync(messageRefId);
        (fact == NoteFact.Done ? note.DoneUtc : note.KeptOpenUtc).ShouldBe(Marked);
    }

    [Test]
    public async Task Clearing_done_leaves_kept_open_and_the_source_facts_as_they_are()
    {
        var messageRefId = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note =>
        {
            note.DoneUtc = Marked;
            note.KeptOpenUtc = Marked;
            note.SourceReadState = SourceReadState.Read;
            note.SourceReadUtc = Seen;
            note.SourceCheckedUtc = Seen;
        });

        (await SetAsync(messageRefId, NoteFact.Done, null)).ShouldBeTrue();
        (await SetAsync(messageRefId, NoteFact.Done, null)).ShouldBeTrue();

        var note = await StoredAsync(messageRefId);
        (note.DoneUtc, note.KeptOpenUtc, note.SourceReadState, note.SourceReadUtc, note.SourceCheckedUtc)
            .ShouldBe((null, Marked, SourceReadState.Read, Seen, Seen));
    }

    [Test]
    public async Task Clearing_kept_open_leaves_done_as_it_is()
    {
        var messageRefId = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note =>
        {
            note.DoneUtc = Marked;
            note.KeptOpenUtc = Marked;
        });

        (await SetAsync(messageRefId, NoteFact.KeptOpen, null)).ShouldBeTrue();

        var note = await StoredAsync(messageRefId);
        (note.DoneUtc, note.KeptOpenUtc).ShouldBe((Marked, null));
    }

    [TestCase(NoteFact.Done, true)]
    [TestCase(NoteFact.Done, false)]
    [TestCase(NoteFact.KeptOpen, true)]
    [TestCase(NoteFact.KeptOpen, false)]
    public async Task A_write_for_an_unknown_reference_or_a_reference_without_a_note_changes_nothing_and_says_so(NoteFact fact, bool set)
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var withoutNote = await NoteStateSeed.RefWithoutNoteAsync(accountId);
        var skipped = await NoteStateSeed.SkippedMailRefAsync(accountId);
        var other = await NoteStateSeed.NoteAsync(accountId);

        (await SetAsync(Guid.NewGuid(), fact, set ? Marked : null)).ShouldBeFalse();
        (await SetAsync(withoutNote, fact, set ? Marked : null)).ShouldBeFalse();
        (await SetAsync(skipped, fact, set ? Marked : null)).ShouldBeFalse();

        var note = await StoredAsync(other);
        (note.DoneUtc, note.KeptOpenUtc).ShouldBe((null, null));
        await using var context = TestDatabase.CreateContext();
        (await context.MessageNotes.CountAsync()).ShouldBe(1);
    }

    [TestCase(NoteFact.Done, true)]
    [TestCase(NoteFact.Done, false)]
    [TestCase(NoteFact.KeptOpen, true)]
    [TestCase(NoteFact.KeptOpen, false)]
    public async Task Every_write_is_one_update_statement_and_no_read_of_the_row(NoteFact fact, bool set)
    {
        var messageRefId = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());
        var recorder = new RecordingCommandInterceptor();
        await using var context = new DistillDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(recorder).Options);

        (await new NoteStateRepository(context).SetFactAsync(messageRefId, fact, set ? Marked : null, CancellationToken.None))
            .ShouldBeTrue();

        recorder.Commands.Count.ShouldBe(1, string.Join(Environment.NewLine, recorder.Commands));
        recorder.Commands[0].ShouldStartWith(UpdateKeyword, Case.Sensitive);
    }

    [Test]
    public async Task A_done_during_a_read_state_write_keeps_both_facts()
    {
        var messageRefId = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync());
        await using var pass = TestDatabase.CreateContext();
        await using var transaction = await pass.Database.BeginTransactionAsync();
        await pass.MessageNotes.Where(note => note.MessageRefId == messageRefId).ExecuteUpdateAsync(setters => setters
            .SetProperty(note => note.SourceReadState, SourceReadState.Read)
            .SetProperty(note => note.SourceReadUtc, Seen)
            .SetProperty(note => note.SourceCheckedUtc, Seen));

        var click = Task.Run(() => SetAsync(messageRefId, NoteFact.Done, Marked));
        await WaitUntilAWriteWaitsForARowLockAsync();
        await transaction.CommitAsync();

        (await click).ShouldBeTrue();
        var note = await StoredAsync(messageRefId);
        (note.DoneUtc, note.SourceReadState, note.SourceReadUtc, note.SourceCheckedUtc).ShouldBe((Marked, SourceReadState.Read, Seen, Seen));
    }

    [Test]
    public async Task The_counts_follow_the_list_filters_and_count_each_state()
    {
        var first = await NoteStateSeed.AccountAsync();
        var second = await NoteStateSeed.AccountAsync();
        await NoteStateSeed.NoteAsync(first, "Offerte Dach", NoteStateSeed.Received);
        await NoteStateSeed.NoteAsync(first, "Rechnung", NoteStateSeed.Received.AddDays(2), note => note.DoneUtc = Marked);
        await NoteStateSeed.NoteAsync(first, "Gelesen", NoteStateSeed.Received.AddDays(3), note =>
        {
            note.SourceReadState = SourceReadState.Read;
            note.SourceReadUtc = Seen;
        });
        await NoteStateSeed.NoteAsync(second, "Offerte Fenster", NoteStateSeed.Received.AddDays(4));
        await NoteStateSeed.SkippedMailRefAsync(first, "Offerte Skipped");
        await NoteStateSeed.RefWithoutNoteAsync(second);

        (await CountAsync(new NoteSelection())).ShouldBe(new NoteStateCounts(2, 1, 1));
        (await CountAsync(new NoteSelection { AccountId = second })).ShouldBe(new NoteStateCounts(1, 0, 0));
        (await CountAsync(new NoteSelection { Search = "offerte" })).ShouldBe(new NoteStateCounts(2, 0, 0));
        (await CountAsync(new NoteSelection { ReceivedBefore = new DateTimeOffset(NoteStateSeed.Received.AddDays(3)) }))
            .ShouldBe(new NoteStateCounts(1, 0, 1));
    }

    [Test]
    public async Task The_counts_equal_the_list_totals_per_state_under_the_same_filters()
    {
        var first = await NoteStateSeed.AccountAsync();
        var second = await NoteStateSeed.AccountAsync(stepBackWhenRead: false);
        await NoteStateSeed.NoteAsync(first, "Offerte Dach", NoteStateSeed.Received);
        await NoteStateSeed.NoteAsync(first, "Offerte Rechnung", NoteStateSeed.Received.AddDays(1), note => note.DoneUtc = Marked);
        await NoteStateSeed.NoteAsync(first, "Offerte Gelesen", NoteStateSeed.Received.AddDays(2), note =>
        {
            note.SourceReadState = SourceReadState.Read;
            note.SourceReadUtc = Seen;
        });
        await NoteStateSeed.NoteAsync(second, "Offerte Gelesen offen", NoteStateSeed.Received.AddDays(3), note =>
        {
            note.SourceReadState = SourceReadState.Gone;
            note.SourceReadUtc = Seen;
        });
        await NoteStateSeed.NoteAsync(second, "Andere", NoteStateSeed.Received.AddDays(4), note => note.KeptOpenUtc = Marked);
        await NoteStateSeed.SkippedMailRefAsync(first, "Offerte Skipped");
        await NoteStateSeed.RefWithoutNoteAsync(second);

        foreach (var selection in new[]
                 {
                     new NoteSelection(),
                     new NoteSelection { AccountId = first },
                     new NoteSelection { Search = "offerte" },
                     new NoteSelection { ReceivedBefore = new DateTimeOffset(NoteStateSeed.Received.AddDays(3)) },
                 })
        {
            var counts = await CountAsync(selection);

            (counts.Open, counts.SteppedBack, counts.Done).ShouldBe(
                (await ListedTotalAsync(selection, NoteStateFilter.Open),
                    await ListedTotalAsync(selection, NoteStateFilter.SteppedBack),
                    await ListedTotalAsync(selection, NoteStateFilter.Done)));
        }
    }

    private static async Task<int> ListedTotalAsync(NoteSelection selection, NoteStateFilter state)
    {
        await using var context = TestDatabase.CreateContext();
        var filter = new NoteListFilter
        {
            MinImportance = selection.MinImportance, Kind = selection.Kind, AccountId = selection.AccountId,
            HasDeadline = selection.HasDeadline, Search = selection.Search, ReceivedBefore = selection.ReceivedBefore, State = state,
        };
        return (await new MessageRepository(context).ListNotesAsync(filter, CancellationToken.None)).TotalCount;
    }

    private static async Task<bool> SetAsync(Guid messageRefId, NoteFact fact, DateTime? setUtc)
    {
        await using var context = TestDatabase.CreateContext();
        return await new NoteStateRepository(context).SetFactAsync(messageRefId, fact, setUtc, CancellationToken.None);
    }

    private static async Task<NoteStateCounts> CountAsync(NoteSelection selection)
    {
        await using var context = TestDatabase.CreateContext();
        return await new NoteStateRepository(context).CountByStateAsync(selection, CancellationToken.None);
    }

    private static async Task<MessageNote> StoredAsync(Guid messageRefId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.AsNoTracking().SingleAsync(note => note.MessageRefId == messageRefId);
    }

    private static async Task WaitUntilAWriteWaitsForARowLockAsync()
    {
        await using var probe = TestDatabase.CreateContext();
        var giveUp = DateTime.UtcNow.AddSeconds(LockWaitTimeoutSeconds);
        while (DateTime.UtcNow < giveUp)
        {
            var waiting = await probe.Database.SqlQueryRaw<int>(
                    "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                .SingleAsync();
            if (waiting > 0)
            {
                return;
            }

            await Task.Delay(LockPollMilliseconds);
        }

        Assert.Fail("The done write never waited for the row lock of the read-state write.");
    }
}
