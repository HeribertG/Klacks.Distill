// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mail;
using MailKit.Net.Imap;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The trash lookup tells a deleted mail from a moved one: a gone UID with a Message-ID found in the trash is deleted, one not found
/// stays gone, nothing is guessed without a trash folder or after a refused search, the number of searches is bounded per pass and a
/// broken connection leaves the unresolved UIDs out, so the next pass asks again.
/// </summary>
[TestFixture]
public class ImapTrashLookupTests
{
    private const string First = "<first@example.org>";
    private const string Second = "<second@example.org>";
    private const string Third = "<third@example.org>";

    [Test]
    public async Task A_gone_mail_found_in_the_trash_is_deleted_and_one_not_found_stays_gone()
    {
        var searched = new List<string>();

        var result = await ImapTrashLookup.ResolveAsync(
            States(new() { [3] = SourceReadState.Gone, [5] = SourceReadState.Gone, [7] = SourceReadState.Read }),
            new Dictionary<long, string> { [3] = First, [5] = Second, [7] = Third },
            10, _ => Task.FromResult(true), Searching(searched, First), CancellationToken.None);

        result.Checked.ShouldBe(new Dictionary<long, SourceReadState>
        {
            [3] = SourceReadState.Deleted, [5] = SourceReadState.Gone, [7] = SourceReadState.Read,
        }, ignoreOrder: true);
        searched.ShouldBe([Second, First]);
        result.ErrorType.ShouldBeNull();
    }

    [Test]
    public async Task Nothing_that_just_left_the_folder_opens_no_trash()
    {
        var opened = false;
        var states = States(new() { [3] = SourceReadState.Read, [5] = SourceReadState.Gone });

        var result = await ImapTrashLookup.ResolveAsync(
            states, new Dictionary<long, string> { [3] = First }, 10,
            _ => Task.FromResult(opened = true), Searching([], First), CancellationToken.None);

        result.ShouldBeSameAs(states);
        opened.ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_trash_folder_a_gone_mail_stays_gone()
    {
        var states = States(new() { [3] = SourceReadState.Gone });

        var result = await ImapTrashLookup.ResolveAsync(
            states, new Dictionary<long, string> { [3] = First }, 10,
            _ => Task.FromResult(false), Searching([], First), CancellationToken.None);

        result.ShouldBeSameAs(states);
    }

    [Test]
    public async Task At_most_the_given_number_of_searches_runs_newest_first_and_the_rest_is_asked_again_next_pass()
    {
        var searched = new List<string>();

        var result = await ImapTrashLookup.ResolveAsync(
            States(new() { [3] = SourceReadState.Gone, [5] = SourceReadState.Gone, [9] = SourceReadState.Gone }),
            new Dictionary<long, string> { [3] = First, [5] = Second, [9] = Third },
            2, _ => Task.FromResult(true), Searching(searched, Third), CancellationToken.None);

        searched.ShouldBe([Third, Second]);
        result.Checked.ShouldBe(
            new Dictionary<long, SourceReadState> { [9] = SourceReadState.Deleted, [5] = SourceReadState.Gone }, ignoreOrder: true);
    }

    [Test]
    public async Task A_refused_search_keeps_the_mail_gone_and_reports_the_error()
    {
        var result = await ImapTrashLookup.ResolveAsync(
            States(new() { [3] = SourceReadState.Gone }), new Dictionary<long, string> { [3] = First }, 10,
            _ => Task.FromResult(true), (_, _) => throw new InvalidOperationException("refused"), CancellationToken.None);

        result.Checked.ShouldBe(new Dictionary<long, SourceReadState> { [3] = SourceReadState.Gone });
        result.ErrorType.ShouldBe(nameof(InvalidOperationException));
        result.ConnectionLost.ShouldBeFalse();
    }

    [Test]
    public async Task A_broken_connection_leaves_the_unresolved_mails_out_and_keeps_what_was_found()
    {
        var result = await ImapTrashLookup.ResolveAsync(
            States(new() { [3] = SourceReadState.Gone, [5] = SourceReadState.Gone, [7] = SourceReadState.Unread }),
            new Dictionary<long, string> { [3] = First, [5] = Second }, 10,
            _ => Task.FromResult(true),
            (messageId, _) => messageId == Second ? Task.FromResult(true) : throw new ImapProtocolException("reset"),
            CancellationToken.None);

        result.Checked.ShouldBe(new Dictionary<long, SourceReadState> { [5] = SourceReadState.Deleted, [7] = SourceReadState.Unread }, ignoreOrder: true);
        result.ConnectionLost.ShouldBeTrue();
        result.ErrorType.ShouldBe(nameof(ImapProtocolException));
    }

    [Test]
    public async Task A_failed_flags_fetch_is_passed_on_unchanged()
    {
        var failed = ImapReadStateResult.Nothing with { ErrorType = nameof(IOException), ConnectionLost = true };

        var result = await ImapTrashLookup.ResolveAsync(
            failed, new Dictionary<long, string> { [3] = First }, 10,
            _ => throw new InvalidOperationException("must not open"), Searching([], First), CancellationToken.None);

        result.ShouldBeSameAs(failed);
    }

    [Test]
    public async Task A_cancelled_pass_is_not_swallowed()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => ImapTrashLookup.ResolveAsync(
            States(new() { [3] = SourceReadState.Gone }), new Dictionary<long, string> { [3] = First }, 10,
            token => Task.FromException<bool>(new OperationCanceledException(token)), Searching([], First), cancelled.Token));
    }

    private static ImapReadStateResult States(Dictionary<long, SourceReadState> checkedStates) =>
        ImapReadStateResult.Nothing with { Checked = checkedStates };

    private static Func<string, CancellationToken, Task<bool>> Searching(List<string> searched, params string[] inTrash) =>
        (messageId, _) =>
        {
            searched.Add(messageId);
            return Task.FromResult(inTrash.Contains(messageId));
        };
}
