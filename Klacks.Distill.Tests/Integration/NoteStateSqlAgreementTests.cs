// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Domain;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The SQL predicates of <c>NoteRowQuery</c> and <see cref="NoteStateRule"/> agree on every one of the 400 fact combinations: each
/// combination is stored once and must be listed under exactly the state filters whose states hold the one the domain rule computes,
/// with the state and reason of the rule: Open holds Open, SteppedBack holds SteppedBack, and Done holds Done and SteppedBack (owner
/// decision of 2026-12-08: the tab «Erledigt» also shows the notes Distill took out of Open itself). The filter sizes are the literal
/// row counts of the plan's state table, so a change of either rule shows here. The All tab is checked
/// against that table itself (rows T1 to T9, written out here, exactly one fits each combination) and its literal reason counts, not
/// against <see cref="NoteStateRule"/>, so a slip in the C# rule's reason shows as well. A pending reference
/// and a mail skipped after failed passes (both without a note) are stored next to them and must be in no tab. The generated SQL
/// shows that the state filter is a <c>WHERE</c> on the fact columns, so the list and its count are narrowed in the database.
/// </summary>
[TestFixture]
public class NoteStateSqlAgreementTests
{
    private const int PageSize = 100;
    private const int OpenCombinations = 188;
    private const int SteppedBackCombinations = 12;
    private const int DoneCombinations = 200;
    private const int DoneTabCombinations = DoneCombinations + SteppedBackCombinations;
    private const string WhereKeyword = "WHERE";

    private static readonly string[] FactColumns =
        ["done_utc", "kept_open_utc", "step_back_when_read", "source_read_state", "expected_action", "deadline"];

    private static readonly DateTime ReadSeen = new(2026, 11, 28, 7, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Listed = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    private static readonly (NoteStateFilter Filter, NoteState[] States, int Size)[] Tabs =
    [
        (NoteStateFilter.Open, [NoteState.Open], OpenCombinations),
        (NoteStateFilter.SteppedBack, [NoteState.SteppedBack], SteppedBackCombinations),
        (NoteStateFilter.Done, [NoteState.Done, NoteState.SteppedBack], DoneTabCombinations),
    ];

    private const string NoReason = "none";
    private const int DoneByYouRows = 200;
    private const int KeptOpenByYouRows = 100;
    private const int NoReasonRows = 70;
    private const int HeldByActionRows = 16;
    private const int HeldByDeadlineRows = 2;
    private const int ReadInSourceRows = 1;
    private const int GoneFromInboxRows = 1;
    private const int DeletedInSourceRows = 10;

    private static readonly SourceReadState[] ReadThere = [SourceReadState.Read, SourceReadState.Gone];

    private static readonly (string Row, Func<NoteStateFacts, bool> Fits, NoteState State, NoteStateReason? Reason)[] StateTable =
    [
        ("T1", facts => facts.DoneUtc != null, NoteState.Done, NoteStateReason.DoneByYou),
        ("T2", facts => facts.DoneUtc == null && facts.KeptOpenUtc != null, NoteState.Open, NoteStateReason.KeptOpenByYou),
        ("T3", facts => facts.DoneUtc == null && facts.KeptOpenUtc == null && !facts.StepBackWhenRead, NoteState.Open, null),
        ("T4", facts => facts.DoneUtc == null && facts.KeptOpenUtc == null && facts.StepBackWhenRead
            && !ReadThere.Contains(facts.SourceReadState) && facts.SourceReadState != SourceReadState.Deleted, NoteState.Open, null),
        ("T5", facts => facts.DoneUtc == null && facts.KeptOpenUtc == null && facts.StepBackWhenRead
            && facts.SourceReadState == SourceReadState.Read && facts.ExpectedAction == null && facts.Deadline == null,
            NoteState.SteppedBack, NoteStateReason.ReadInSource),
        ("T6", facts => facts.DoneUtc == null && facts.KeptOpenUtc == null && facts.StepBackWhenRead
            && facts.SourceReadState == SourceReadState.Gone && facts.ExpectedAction == null && facts.Deadline == null,
            NoteState.SteppedBack, NoteStateReason.GoneFromInbox),
        ("T7", facts => facts.DoneUtc == null && facts.KeptOpenUtc == null && facts.StepBackWhenRead
            && ReadThere.Contains(facts.SourceReadState) && facts.ExpectedAction == null && facts.Deadline != null,
            NoteState.Open, NoteStateReason.HeldByDeadline),
        ("T8", facts => facts.DoneUtc == null && facts.KeptOpenUtc == null && facts.StepBackWhenRead
            && ReadThere.Contains(facts.SourceReadState) && facts.ExpectedAction != null,
            NoteState.Open, NoteStateReason.HeldByAction),
        ("T9", facts => facts.DoneUtc == null && facts.KeptOpenUtc == null && facts.StepBackWhenRead
            && facts.SourceReadState == SourceReadState.Deleted, NoteState.SteppedBack, NoteStateReason.DeletedInSource),
    ];

    private static readonly Dictionary<string, int> ReasonCounts = new(StringComparer.Ordinal)
    {
        [nameof(NoteStateReason.DoneByYou)] = DoneByYouRows,
        [nameof(NoteStateReason.KeptOpenByYou)] = KeptOpenByYouRows,
        [NoReason] = NoReasonRows,
        [nameof(NoteStateReason.HeldByAction)] = HeldByActionRows,
        [nameof(NoteStateReason.HeldByDeadline)] = HeldByDeadlineRows,
        [nameof(NoteStateReason.ReadInSource)] = ReadInSourceRows,
        [nameof(NoteStateReason.GoneFromInbox)] = GoneFromInboxRows,
        [nameof(NoteStateReason.DeletedInSource)] = DeletedInSourceRows,
    };

    private Dictionary<string, NoteStateFacts> _seeded = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        var switchOn = await NoteStateSeed.AccountAsync(stepBackWhenRead: true);
        var switchOff = await NoteStateSeed.AccountAsync(stepBackWhenRead: false);
        await NoteStateSeed.RefWithoutNoteAsync(switchOn);
        await NoteStateSeed.SkippedMailRefAsync(switchOn);
        _seeded = new Dictionary<string, NoteStateFacts>(StringComparer.Ordinal);
        var on = new List<(string, DateTime, Action<MessageNote>?)>();
        var off = new List<(string, DateTime, Action<MessageNote>?)>();
        var index = 0;
        foreach (var facts in NoteStateCombinations.All())
        {
            var label = $"combination-{index++:D3}";
            _seeded[label] = facts;
            (facts.StepBackWhenRead ? on : off).Add((label, NoteStateSeed.Received, note => Apply(note, facts)));
        }

        await NoteStateSeed.NotesAsync(switchOn, on);
        await NoteStateSeed.NotesAsync(switchOff, off);
    }

    [Test]
    public async Task Every_combination_is_listed_under_exactly_the_state_filters_that_hold_the_state_the_domain_rule_computes()
    {
        foreach (var (filter, states, size) in Tabs)
        {
            var listed = (await ListAllAsync(filter)).Select(item => item.Subject).ToList();
            var expected = _seeded.Where(entry => states.Contains(NoteStateRule.Evaluate(entry.Value).State)).Select(entry => entry.Key);

            listed.Count.ShouldBe(size, filter.ToString());
            listed.ShouldBe(expected, ignoreOrder: true, filter.ToString());
        }

        (OpenCombinations + DoneTabCombinations).ShouldBe(_seeded.Count, "Open and Done together hold every combination once");
    }

    [Test]
    public async Task The_all_tab_lists_every_combination_with_the_state_and_reason_of_the_plans_state_table()
    {
        var all = await ListAllAsync(NoteStateFilter.All);

        all.Count.ShouldBe(_seeded.Count);
        foreach (var item in all)
        {
            var facts = _seeded[item.Subject];
            var row = StateTable.Where(entry => entry.Fits(facts)).ShouldHaveSingleItem($"{item.Subject}: {facts}");
            (item.State, item.StateReason).ShouldBe((row.State, row.Reason), $"{item.Subject} ({row.Row}): {facts}");
        }

        all.GroupBy(item => item.StateReason).ToDictionary(group => group.Key?.ToString() ?? NoReason, group => group.Count())
            .ShouldBe(ReasonCounts, ignoreOrder: true);
    }

    [Test]
    public async Task The_counts_are_the_tab_sizes_of_the_state_table()
    {
        await using var context = TestDatabase.CreateContext();

        var counts = await new NoteStateRepository(context).CountByStateAsync(new NoteSelection(), Listed, CancellationToken.None);

        (counts.Open, counts.SteppedBack, counts.Done, counts.ListedAtUtc)
            .ShouldBe((OpenCombinations, SteppedBackCombinations, DoneTabCombinations, Listed));
    }

    [TestCase(NoteStateFilter.Open)]
    [TestCase(NoteStateFilter.SteppedBack)]
    [TestCase(NoteStateFilter.Done)]
    public void The_open_stepped_back_and_done_filters_are_a_where_clause_on_every_fact_column(NoteStateFilter state)
    {
        var where = WhereClause(state);

        foreach (var column in FactColumns)
        {
            where.ShouldContain(column, Case.Sensitive);
        }
    }

    private static string WhereClause(NoteStateFilter state)
    {
        using var context = TestDatabase.CreateContext();
        var sql = NoteRowQuery.InState(NoteRowQuery.Filtered(context, new NoteListFilter()), state).ToQueryString();
        var start = sql.IndexOf(WhereKeyword, StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, sql);
        return sql[start..];
    }

    private static void Apply(MessageNote note, NoteStateFacts facts)
    {
        note.DoneUtc = facts.DoneUtc;
        note.KeptOpenUtc = facts.KeptOpenUtc;
        note.SourceReadState = facts.SourceReadState;
        note.SourceReadUtc = facts.SourceReadState is SourceReadState.Read or SourceReadState.Gone or SourceReadState.Deleted ? ReadSeen : null;
        note.ExpectedAction = facts.ExpectedAction;
        note.Deadline = facts.Deadline;
    }

    private static async Task<List<NoteListItem>> ListAllAsync(NoteStateFilter state)
    {
        var items = new List<NoteListItem>();
        for (var page = ListPaging.FirstPage; ; page++)
        {
            await using var context = TestDatabase.CreateContext();
            var result = await new MessageRepository(context).ListNotesAsync(
                new NoteListFilter { State = state, Sort = NoteSort.Received, Page = page, PageSize = PageSize }, CancellationToken.None);
            items.AddRange(result.Items);
            if (result.Items.Count == 0 || items.Count >= result.TotalCount)
            {
                return items;
            }
        }
    }
}
