// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The owner's facts on notes: idempotent writes that keep the first time, writes that touch only their own column (also while a
/// pass writes the read state of the same row), unknown notes, the counts by state under the list filters and the list time, and
/// "mark all shown done" with its snapshot and list time. Every count and bulk here uses the list time <c>Listed</c>; the seeded
/// notes are created before it unless a test says otherwise.
/// </summary>
[TestFixture]
public class NoteStateRepositoryTests
{
    private const int LockWaitTimeoutSeconds = 10;
    private const int LockPollMilliseconds = 50;
    private const string UpdateKeyword = "UPDATE";
    private const string CountKeyword = "count(";
    private const string CoalesceKeyword = "COALESCE";
    private const string Md5Call = "md5(";
    private const string OrderedAggregate = "ORDER BY";
    private const int ShownNotes = 3;

    private static readonly DateTime Listed = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);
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

    [TestCase(SourceReadState.Read)]
    [TestCase(SourceReadState.Gone)]
    [TestCase(SourceReadState.Deleted)]
    public async Task Reopening_a_note_read_moved_or_deleted_in_its_source_clears_done_and_keeps_it_open(SourceReadState readState)
    {
        var messageRefId = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note =>
        {
            note.DoneUtc = Seen;
            note.SourceReadState = readState;
            note.SourceReadUtc = Seen;
        });

        (await ReopenAsync(messageRefId)).ShouldBeTrue();

        var note = await StoredAsync(messageRefId);
        (note.DoneUtc, note.KeptOpenUtc, note.SourceReadState).ShouldBe((null, Marked, readState));
    }

    [Test]
    public async Task Reopening_keeps_an_earlier_kept_open_time()
    {
        var messageRefId = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note =>
        {
            note.DoneUtc = Marked;
            note.KeptOpenUtc = Seen;
            note.SourceReadState = SourceReadState.Gone;
            note.SourceReadUtc = Seen;
        });

        (await ReopenAsync(messageRefId)).ShouldBeTrue();

        var note = await StoredAsync(messageRefId);
        (note.DoneUtc, note.KeptOpenUtc).ShouldBe((null, Seen));
    }

    [Test]
    public async Task Reopening_a_note_not_read_in_its_source_only_clears_done()
    {
        var messageRefId = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note => note.DoneUtc = Seen);

        (await ReopenAsync(messageRefId)).ShouldBeTrue();
        (await ReopenAsync(Guid.NewGuid())).ShouldBeFalse();

        var note = await StoredAsync(messageRefId);
        (note.DoneUtc, note.KeptOpenUtc).ShouldBe((null, null));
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

        Numbers(await CountAsync(new NoteSelection())).ShouldBe((2, 1, 2, Listed));
        Numbers(await CountAsync(new NoteSelection { AccountId = second })).ShouldBe((1, 0, 0, Listed));
        Numbers(await CountAsync(new NoteSelection { Search = "offerte" })).ShouldBe((2, 0, 0, Listed));
        Numbers(await CountAsync(new NoteSelection { ReceivedBefore = new DateTimeOffset(NoteStateSeed.Received.AddDays(3)) }))
            .ShouldBe((1, 0, 1, Listed));
    }

    [Test]
    public async Task The_counts_hold_the_notes_created_up_to_the_list_time_inclusive_and_not_one_microsecond_later()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await NoteStateSeed.NoteAsync(accountId, "At the list time", NoteStateSeed.Received, note => note.CreatedUtc = Listed);
        await NoteStateSeed.NoteAsync(accountId, "Done at the list time", NoteStateSeed.Received, note =>
        {
            note.CreatedUtc = Listed;
            note.DoneUtc = Seen;
        });
        await NoteStateSeed.NoteAsync(accountId, "After the list time", NoteStateSeed.Received, note => note.CreatedUtc = Listed.AddTicks(TimeSpan.TicksPerMicrosecond));

        Numbers(await CountAsync(new NoteSelection())).ShouldBe((1, 0, 1, Listed));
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

    [Test]
    public async Task Marking_the_shown_notes_marks_exactly_the_filtered_tab_and_nothing_else()
    {
        var shown = await NoteStateSeed.AccountAsync();
        var other = await NoteStateSeed.AccountAsync();
        var shownIds = await SeedOpenAsync(shown, ShownNotes);
        var otherId = await NoteStateSeed.NoteAsync(other);
        var doneBefore = await NoteStateSeed.NoteAsync(shown, facts: note => note.DoneUtc = Seen);
        await NoteStateSeed.SkippedMailRefAsync(shown);
        await NoteStateSeed.RefWithoutNoteAsync(shown);

        var outcome = await MarkAsync(new NoteSelection { AccountId = shown }, NoteStateFilter.Open, ShownNotes);

        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.Marked, ShownNotes));
        foreach (var id in shownIds)
        {
            (await StoredAsync(id)).DoneUtc.ShouldBe(Marked);
        }

        (await StoredAsync(otherId)).DoneUtc.ShouldBeNull();
        (await StoredAsync(doneBefore)).DoneUtc.ShouldBe(Seen);
    }

    [Test]
    public async Task The_stepped_back_tab_can_be_marked_and_the_open_one_stays()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var open = await NoteStateSeed.NoteAsync(accountId);
        var steppedBack = await NoteStateSeed.NoteAsync(accountId, facts: note =>
        {
            note.SourceReadState = SourceReadState.Read;
            note.SourceReadUtc = Seen;
        });

        (await MarkAsync(new NoteSelection(), NoteStateFilter.SteppedBack, 1)).Result.ShouldBe(MarkShownNotesDoneResult.Marked);

        (await StoredAsync(steppedBack)).DoneUtc.ShouldBe(Marked);
        (await StoredAsync(open)).DoneUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_kept_open_note_of_the_open_tab_is_marked_and_keeps_its_kept_open_time()
    {
        var kept = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note => note.KeptOpenUtc = Seen);

        (await MarkAsync(new NoteSelection(), NoteStateFilter.Open, 1))
            .ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.Marked, 1));

        var note = await StoredAsync(kept);
        (note.DoneUtc, note.KeptOpenUtc).ShouldBe((Marked, Seen));
    }

    [Test]
    public async Task A_note_created_after_the_list_time_is_not_marked_and_the_shown_notes_are()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var shownIds = await SeedOpenAsync(accountId, ShownNotes);
        var arrived = await NoteStateSeed.NoteAsync(
            accountId, "Arrived after the count", NoteStateSeed.Received, note => note.CreatedUtc = Listed.AddTicks(TimeSpan.TicksPerMicrosecond));

        var outcome = await MarkAsync(new NoteSelection(), NoteStateFilter.Open, ShownNotes);

        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.Marked, ShownNotes));
        (await StoredAsync(arrived)).DoneUtc.ShouldBeNull();
        foreach (var id in shownIds)
        {
            (await StoredAsync(id)).DoneUtc.ShouldBe(Marked);
        }
    }

    [Test]
    public async Task A_note_created_before_the_list_time_but_not_counted_makes_the_bulk_a_conflict_and_marks_nothing()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var shownIds = await SeedOpenAsync(accountId, ShownNotes);
        var committedLate = await NoteStateSeed.NoteAsync(accountId, "Created before the count, committed after it");

        var outcome = await MarkAsync(new NoteSelection(), NoteStateFilter.Open, ShownNotes);

        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.CountChanged, 0));
        foreach (var id in shownIds.Append(committedLate))
        {
            (await StoredAsync(id)).DoneUtc.ShouldBeNull();
        }
    }

    [Test]
    public async Task A_note_written_during_the_bulk_is_not_marked()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var shownIds = await SeedOpenAsync(accountId, ShownNotes);
        var arrived = Guid.Empty;
        var interceptor = new AfterFirstCountInterceptor(async () => arrived = await NoteStateSeed.NoteAsync(accountId, "Arrived during"));

        var outcome = await MarkWithAsync(interceptor, new NoteSelection(), NoteStateFilter.Open, ShownNotes);

        interceptor.Fired.ShouldBeTrue();
        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.Marked, ShownNotes));
        (await StoredAsync(arrived)).DoneUtc.ShouldBeNull();
        foreach (var id in shownIds)
        {
            (await StoredAsync(id)).DoneUtc.ShouldBe(Marked);
        }
    }

    [Test]
    public async Task A_bulk_meeting_a_concurrent_change_of_one_of_its_notes_is_a_conflict_and_marks_nothing()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        var shownIds = await SeedOpenAsync(accountId, ShownNotes);
        var interceptor = new AfterFirstCountInterceptor(async () =>
        {
            await using var otherTab = TestDatabase.CreateContext();
            await new NoteStateRepository(otherTab).SetFactAsync(shownIds[0], NoteFact.KeptOpen, Seen, CancellationToken.None);
        });

        var outcome = await MarkWithAsync(interceptor, new NoteSelection(), NoteStateFilter.Open, ShownNotes);

        interceptor.Fired.ShouldBeTrue();
        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.CountChanged, 0));
        foreach (var id in shownIds)
        {
            (await StoredAsync(id)).DoneUtc.ShouldBeNull();
        }

        (await StoredAsync(shownIds[0])).KeptOpenUtc.ShouldBe(Seen);
    }

    [Test]
    public async Task A_bulk_whose_notes_are_deleted_meanwhile_is_a_conflict()
    {
        var accountId = await NoteStateSeed.AccountAsync();
        await SeedOpenAsync(accountId, ShownNotes);
        var interceptor = new AfterFirstCountInterceptor(async () =>
        {
            await using var removal = TestDatabase.CreateContext();
            await removal.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM source_account WHERE id = {accountId}");
        });

        var outcome = await MarkWithAsync(interceptor, new NoteSelection(), NoteStateFilter.Open, ShownNotes);

        interceptor.Fired.ShouldBeTrue();
        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.CountChanged, 0));
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_bulk_sends_one_count_and_one_update_that_keeps_a_stored_done_time()
    {
        await SeedOpenAsync(await NoteStateSeed.AccountAsync(), ShownNotes);
        var recorder = new RecordingCommandInterceptor();
        await using var context = new DistillDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(recorder).Options);

        var digest = await DigestAsync(new NoteSelection(), NoteStateFilter.Open);

        (await new NoteStateRepository(context).MarkShownDoneAsync(
                new NoteSelection(), NoteStateFilter.Open, ShownNotes, digest, Listed, Marked, CancellationToken.None))
            .ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.Marked, ShownNotes));

        var commands = string.Join(Environment.NewLine, recorder.Commands);
        recorder.Commands.Count.ShouldBe(2, commands);
        recorder.Commands[0].ShouldContain(CountKeyword, Case.Insensitive, commands);
        recorder.Commands[0].ShouldContain(Md5Call, Case.Sensitive, commands);
        recorder.Commands[0].ShouldContain(OrderedAggregate, Case.Sensitive, commands);
        recorder.Commands[1].ShouldStartWith(UpdateKeyword, Case.Sensitive, commands);
        recorder.Commands[1].ShouldContain(CoalesceKeyword, Case.Sensitive, commands);
    }

    [Test]
    public async Task Another_database_error_during_the_bulk_is_not_a_conflict_and_marks_nothing()
    {
        var shownIds = await SeedOpenAsync(await NoteStateSeed.AccountAsync(), ShownNotes);
        var failing = new FailingUpdateInterceptor();
        var digest = await DigestAsync(new NoteSelection(), NoteStateFilter.Open);
        await using var context = new DistillDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(failing).Options);

        var thrown = Assert.CatchAsync(() =>
            new NoteStateRepository(context).MarkShownDoneAsync(
                new NoteSelection(), NoteStateFilter.Open, ShownNotes, digest, Listed, Marked, CancellationToken.None));

        failing.Fired.ShouldBeTrue();
        var sqlStates = SqlStatesOf(thrown);
        sqlStates.ShouldContain(PostgresErrorCodes.DivisionByZero);
        sqlStates.ShouldNotContain(PostgresErrorCodes.SerializationFailure);
        foreach (var id in shownIds)
        {
            (await StoredAsync(id)).DoneUtc.ShouldBeNull();
        }
    }

    [Test]
    public async Task A_deadlock_with_a_concurrent_delete_during_the_bulk_is_a_conflict_and_marks_nothing()
    {
        var shownIds = await SeedOpenAsync(await NoteStateSeed.AccountAsync(), ShownNotes);
        var deadlocking = new DeadlockingUpdateInterceptor();
        var digest = await DigestAsync(new NoteSelection(), NoteStateFilter.Open);
        await using var context = new DistillDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(deadlocking).Options);

        var outcome = await new NoteStateRepository(context).MarkShownDoneAsync(
            new NoteSelection(), NoteStateFilter.Open, ShownNotes, digest, Listed, Marked, CancellationToken.None);

        deadlocking.Fired.ShouldBeTrue();
        outcome.ShouldBe(new MarkShownNotesDoneOutcome(MarkShownNotesDoneResult.CountChanged, 0));
        foreach (var id in shownIds)
        {
            (await StoredAsync(id)).DoneUtc.ShouldBeNull();
        }
    }

    private static List<string> SqlStatesOf(Exception? exception)
    {
        var states = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                states.Add(postgres.SqlState);
            }
        }

        return states;
    }

    private static async Task<List<Guid>> SeedOpenAsync(Guid accountId, int count) =>
        await NoteStateSeed.NotesAsync(accountId, Enumerable.Range(0, count)
            .Select(index => ($"Shown {index}", NoteStateSeed.Received.AddMinutes(index), (Action<MessageNote>?)null))
            .ToList());

    private static async Task<MarkShownNotesDoneOutcome> MarkAsync(NoteSelection selection, NoteStateFilter state, int shownCount)
    {
        var digest = await DigestAsync(selection, state);
        await using var context = TestDatabase.CreateContext();
        return await new NoteStateRepository(context).MarkShownDoneAsync(
            selection, state, shownCount, digest, Listed, Marked, CancellationToken.None);
    }

    private static async Task<MarkShownNotesDoneOutcome> MarkWithAsync(
        AfterFirstCountInterceptor interceptor, NoteSelection selection, NoteStateFilter state, int shownCount)
    {
        var digest = await DigestAsync(selection, state);
        await using var context = new DistillDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(interceptor).Options);
        return await new NoteStateRepository(context).MarkShownDoneAsync(
            selection, state, shownCount, digest, Listed, Marked, CancellationToken.None);
    }

    private static async Task<string> DigestAsync(NoteSelection selection, NoteStateFilter state)
    {
        var counts = await CountAsync(selection);
        return state == NoteStateFilter.SteppedBack ? counts.SteppedBackDigest : counts.OpenDigest;
    }

    private static (int Open, int SteppedBack, int Done, DateTime ListedAtUtc) Numbers(NoteStateCounts counts) =>
        (counts.Open, counts.SteppedBack, counts.Done, counts.ListedAtUtc);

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

    private static async Task<bool> ReopenAsync(Guid messageRefId)
    {
        await using var context = TestDatabase.CreateContext();
        return await new NoteStateRepository(context).ReopenAsync(messageRefId, Marked, CancellationToken.None);
    }

    private static async Task<bool> SetAsync(Guid messageRefId, NoteFact fact, DateTime? setUtc)
    {
        await using var context = TestDatabase.CreateContext();
        return await new NoteStateRepository(context).SetFactAsync(messageRefId, fact, setUtc, CancellationToken.None);
    }

    private static async Task<NoteStateCounts> CountAsync(NoteSelection selection)
    {
        await using var context = TestDatabase.CreateContext();
        return await new NoteStateRepository(context).CountByStateAsync(selection, Listed, CancellationToken.None);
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
