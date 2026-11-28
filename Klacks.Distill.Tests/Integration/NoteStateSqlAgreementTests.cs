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
/// The SQL predicates of <c>NoteRowQuery</c> and <see cref="NoteStateRule"/> agree on every one of the 320 fact combinations: each
/// combination is stored once and must be listed in exactly the tab the domain rule computes, with the state and reason of the rule.
/// The tab sizes are the literal row counts of the plan's state table, so a change of either rule shows here. A pending reference
/// and a mail skipped after failed passes (both without a note) are stored next to them and must be in no tab. The generated SQL
/// shows that the state filter is a <c>WHERE</c> on the fact columns, so the list and its count are narrowed in the database.
/// </summary>
[TestFixture]
public class NoteStateSqlAgreementTests
{
    private const int PageSize = 100;
    private const int OpenCombinations = 158;
    private const int SteppedBackCombinations = 2;
    private const int DoneCombinations = 160;
    private const string WhereKeyword = "WHERE";
    private const string DoneColumn = "done_utc";

    private static readonly string[] FactColumns =
        [DoneColumn, "kept_open_utc", "step_back_when_read", "source_read_state", "expected_action", "deadline"];

    private static readonly DateTime ReadSeen = new(2026, 11, 28, 7, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Listed = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    private static readonly (NoteStateFilter Filter, NoteState State)[] Tabs =
    [
        (NoteStateFilter.Open, NoteState.Open),
        (NoteStateFilter.SteppedBack, NoteState.SteppedBack),
        (NoteStateFilter.Done, NoteState.Done),
    ];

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
    public async Task Every_combination_lands_in_exactly_the_tab_the_domain_rule_computes()
    {
        var tabs = new Dictionary<string, NoteState>(StringComparer.Ordinal);
        foreach (var (filter, state) in Tabs)
        {
            foreach (var item in await ListAllAsync(filter))
            {
                tabs.TryAdd(item.Subject, state).ShouldBeTrue($"{item.Subject} is listed in two tabs");
            }
        }

        tabs.Count.ShouldBe(_seeded.Count, "every combination is in one tab");
        tabs.Values.Count(state => state == NoteState.Open).ShouldBe(OpenCombinations);
        tabs.Values.Count(state => state == NoteState.SteppedBack).ShouldBe(SteppedBackCombinations);
        tabs.Values.Count(state => state == NoteState.Done).ShouldBe(DoneCombinations);
        foreach (var (label, facts) in _seeded)
        {
            tabs[label].ShouldBe(NoteStateRule.Evaluate(facts).State, $"{label}: {facts}");
        }
    }

    [Test]
    public async Task The_all_tab_lists_every_combination_with_the_state_and_reason_of_its_stored_facts()
    {
        var all = await ListAllAsync(NoteStateFilter.All);

        all.Count.ShouldBe(_seeded.Count);
        foreach (var item in all)
        {
            var verdict = NoteStateRule.Evaluate(_seeded[item.Subject]);
            (item.State, item.StateReason).ShouldBe((verdict.State, verdict.Reason), item.Subject);
        }
    }

    [Test]
    public async Task The_counts_are_the_tab_sizes_of_the_state_table()
    {
        await using var context = TestDatabase.CreateContext();

        var counts = await new NoteStateRepository(context).CountByStateAsync(new NoteSelection(), Listed, CancellationToken.None);

        counts.ShouldBe(new NoteStateCounts(OpenCombinations, SteppedBackCombinations, DoneCombinations, Listed));
    }

    [TestCase(NoteStateFilter.Open)]
    [TestCase(NoteStateFilter.SteppedBack)]
    public void The_open_and_stepped_back_filters_are_a_where_clause_on_every_fact_column(NoteStateFilter state)
    {
        var where = WhereClause(state);

        foreach (var column in FactColumns)
        {
            where.ShouldContain(column, Case.Sensitive);
        }
    }

    [Test]
    public void The_done_filter_is_a_where_clause_on_the_done_time()
    {
        WhereClause(NoteStateFilter.Done).ShouldContain(DoneColumn, Case.Sensitive);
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
        note.SourceReadUtc = facts.SourceReadState is SourceReadState.Read or SourceReadState.Gone ? ReadSeen : null;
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
