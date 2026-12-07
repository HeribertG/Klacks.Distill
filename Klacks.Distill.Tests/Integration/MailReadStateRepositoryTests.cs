// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class MailReadStateRepositoryTests
{
    private const long Validity = 7;
    private const int Plenty = 500;

    private static readonly DateTime Now = new(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Earlier = Now.AddDays(-1);
    private static readonly DateTime Since = Now.AddDays(-14);

    private Guid _account;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _account = await NoteStateSeed.AccountAsync();
    }

    [Test]
    public async Task The_candidates_are_the_open_source_states_newest_first_and_then_the_stepped_back_ones()
    {
        await MailReadStateSeed.NoteAsync(_account, "7:1", Now.AddDays(-1));
        await MailReadStateSeed.NoteAsync(_account, "7:2", Now.AddDays(-2), note => note.SourceReadState = SourceReadState.Unread);
        await MailReadStateSeed.NoteAsync(_account, "7:3", Now.AddHours(-1), Read);
        await MailReadStateSeed.NoteAsync(_account, "7:4", Now.AddHours(-3), Gone);

        var candidates = await ListAsync(Plenty);

        candidates.ShouldBe(["7:1", "7:2", "7:3", "7:4"]);
    }

    [Test]
    public async Task Done_expired_too_old_and_other_validity_notes_and_other_accounts_are_no_candidates()
    {
        var other = await NoteStateSeed.AccountAsync();
        await MailReadStateSeed.NoteAsync(_account, "7:1", Earlier, note => note.DoneUtc = Earlier);
        await MailReadStateSeed.NoteAsync(_account, "7:2", Earlier, note => note.ExpiresUtc = Now);
        await MailReadStateSeed.NoteAsync(_account, "7:3", Now.AddDays(-15));
        await MailReadStateSeed.NoteAsync(_account, "6:4", Earlier);
        await MailReadStateSeed.NoteAsync(_account, "71:5", Earlier);
        await MailReadStateSeed.NoteAsync(other, "7:6", Earlier);
        await MailReadStateSeed.NoteAsync(_account, "7:9", Earlier, note => note.KeptOpenUtc = Earlier);

        var candidates = await ListAsync(Plenty);

        candidates.ShouldBe(["7:9"]);
    }

    [Test]
    public async Task At_most_the_given_number_of_candidates_is_listed()
    {
        await MailReadStateSeed.NoteAsync(_account, "7:1", Now.AddHours(-3));
        await MailReadStateSeed.NoteAsync(_account, "7:2", Now.AddHours(-2));
        await MailReadStateSeed.NoteAsync(_account, "7:3", Now.AddHours(-1));

        var candidates = await ListAsync(2);

        candidates.ShouldBe(["7:3", "7:2"]);
    }

    [Test]
    public async Task A_state_is_written_only_on_notes_whose_state_changes()
    {
        await MailReadStateSeed.NoteAsync(_account, "7:1", Earlier);
        await MailReadStateSeed.NoteAsync(_account, "7:2", Earlier, Read);

        var changed = await Repository().SaveReadStateAsync(_account, ["7:1", "7:2"], SourceReadState.Read, Now, CancellationToken.None);

        changed.ShouldBe(1);
        var fresh = await MailReadStateSeed.ReadAsync(_account, "7:1");
        fresh.SourceReadState.ShouldBe(SourceReadState.Read);
        fresh.SourceReadUtc.ShouldBe(Now);
        fresh.SourceCheckedUtc.ShouldBe(Now);
        var kept = await MailReadStateSeed.ReadAsync(_account, "7:2");
        kept.SourceReadUtc.ShouldBe(Earlier);
        kept.SourceCheckedUtc.ShouldBe(Earlier);
    }

    [Test]
    public async Task Unread_again_clears_the_read_time_and_gone_after_read_takes_a_new_one()
    {
        await MailReadStateSeed.NoteAsync(_account, "7:1", Earlier, Read);
        await MailReadStateSeed.NoteAsync(_account, "7:2", Earlier, Read);

        await Repository().SaveReadStateAsync(_account, ["7:1"], SourceReadState.Unread, Now, CancellationToken.None);
        await Repository().SaveReadStateAsync(_account, ["7:2"], SourceReadState.Gone, Now, CancellationToken.None);

        var unread = await MailReadStateSeed.ReadAsync(_account, "7:1");
        unread.SourceReadState.ShouldBe(SourceReadState.Unread);
        unread.SourceReadUtc.ShouldBeNull();
        unread.SourceCheckedUtc.ShouldBe(Now);
        var gone = await MailReadStateSeed.ReadAsync(_account, "7:2");
        gone.SourceReadState.ShouldBe(SourceReadState.Gone);
        gone.SourceReadUtc.ShouldBe(Now);
    }

    [Test]
    public async Task The_owners_facts_are_never_touched()
    {
        await MailReadStateSeed.NoteAsync(_account, "7:1", Earlier, note =>
        {
            note.DoneUtc = Earlier;
            note.KeptOpenUtc = Earlier;
        });

        await Repository().SaveReadStateAsync(_account, ["7:1"], SourceReadState.Read, Now, CancellationToken.None);

        var note = await MailReadStateSeed.ReadAsync(_account, "7:1");
        note.DoneUtc.ShouldBe(Earlier);
        note.KeptOpenUtc.ShouldBe(Earlier);
        note.SourceReadState.ShouldBe(SourceReadState.Read);
    }

    [Test]
    public async Task Only_the_notes_of_the_given_account_are_written()
    {
        var other = await NoteStateSeed.AccountAsync();
        await MailReadStateSeed.NoteAsync(other, "7:1", Earlier);

        var changed = await Repository().SaveReadStateAsync(_account, ["7:1"], SourceReadState.Read, Now, CancellationToken.None);

        changed.ShouldBe(0);
        (await MailReadStateSeed.ReadAsync(other, "7:1")).SourceReadState.ShouldBe(SourceReadState.Unknown);
    }

    [Test]
    public async Task Unknown_is_never_written_as_an_answer()
    {
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() =>
            Repository().SaveReadStateAsync(_account, ["7:1"], SourceReadState.Unknown, Now, CancellationToken.None));
    }

    [Test]
    public async Task A_new_uid_validity_sets_the_notes_stored_under_another_one_to_unknown()
    {
        await MailReadStateSeed.NoteAsync(_account, "6:1", Earlier, Read);
        await MailReadStateSeed.NoteAsync(_account, "6:2", Earlier);
        await MailReadStateSeed.NoteAsync(_account, "7:3", Earlier, Read);
        await MailReadStateSeed.NoteAsync(_account, "71:5", Earlier, Read);
        var other = await NoteStateSeed.AccountAsync();
        await MailReadStateSeed.NoteAsync(other, "6:9", Earlier, Read);

        var forgotten = await Repository().ForgetOtherUidValidityAsync(_account, Validity, Now, CancellationToken.None);

        forgotten.ShouldBe(2);
        var old = await MailReadStateSeed.ReadAsync(_account, "6:1");
        old.SourceReadState.ShouldBe(SourceReadState.Unknown);
        old.SourceReadUtc.ShouldBeNull();
        old.SourceCheckedUtc.ShouldBe(Now);
        (await MailReadStateSeed.ReadAsync(_account, "6:2")).SourceCheckedUtc.ShouldBeNull();
        (await MailReadStateSeed.ReadAsync(_account, "7:3")).SourceReadState.ShouldBe(SourceReadState.Read);
        (await MailReadStateSeed.ReadAsync(_account, "71:5")).SourceReadState.ShouldBe(SourceReadState.Unknown);
        var otherAccount = await MailReadStateSeed.ReadAsync(other, "6:9");
        otherAccount.SourceReadState.ShouldBe(SourceReadState.Read);
        otherAccount.SourceReadUtc.ShouldBe(Earlier);
    }

    [Test]
    public async Task A_note_received_exactly_at_the_start_of_the_check_window_is_a_candidate()
    {
        await MailReadStateSeed.NoteAsync(_account, "7:1", Since);

        var candidates = await ListAsync(Plenty);

        candidates.ShouldBe(["7:1"]);
    }

    private static void Read(MessageNote note)
    {
        note.SourceReadState = SourceReadState.Read;
        note.SourceReadUtc = Earlier;
        note.SourceCheckedUtc = Earlier;
    }

    private static void Gone(MessageNote note)
    {
        note.SourceReadState = SourceReadState.Gone;
        note.SourceReadUtc = Earlier;
        note.SourceCheckedUtc = Earlier;
    }

    private static MailReadStateRepository Repository() => new(TestDatabase.CreateContext());

    private Task<IReadOnlyList<string>> ListAsync(int take) =>
        Repository().ListCheckCandidatesAsync(_account, Validity, Since, Now, take, CancellationToken.None);
}
