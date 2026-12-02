// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MastodonPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A real pass over a Mastodon account on the test database: the real pipeline, chat pass and Mastodon reader against the in-memory
/// instance. Template notes (notify-only without preview) show what a note carries: the sender and, for a mention or a reply, the
/// instance host as the label. Only the mention type ever becomes a reference.
/// </summary>
[TestFixture]
public class MastodonPipelineTests
{
    private const string BobAddress = "bob@remote.example";
    private const int PageSize = MastodonDefaults.PageLimit;
    private const int PassCap = MastodonDefaults.MaxNewMessagesPerPass;

    private MastodonPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MastodonPipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_mention_becomes_one_note_with_the_sender_and_the_host_label()
    {
        _rig.Server.Add(Note(1));

        await _rig.RunAsync();

        var reference = (await RefsAsync()).Single();
        reference.Platform.ShouldBe(MessagePlatform.Mastodon);
        reference.ExternalId.ShouldBe(ExternalId(1));
        reference.ChatContext.ShouldBe(ChatContext.Mention);
        reference.SenderName.ShouldBe("Bob");
        reference.SenderAddress.ShouldBe(BobAddress);
        reference.Subject.ShouldBe(DefaultHost);
        reference.ExcludedFromAi.ShouldBeTrue();
        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        note.Topic.ShouldContain("Bob");
        note.Gist.ShouldContain("Bob");
        note.Gist.ShouldContain(DefaultHost);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_direct_message_becomes_a_direct_note_without_a_label()
    {
        _rig.Server.Add(Note(1, visibility: "direct"));

        await _rig.RunAsync();

        var reference = (await RefsAsync()).Single();
        reference.ChatContext.ShouldBe(ChatContext.DirectMessage);
        reference.Subject.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        note.Topic.ShouldContain("Bob");
        note.Gist.ShouldContain("Bob");
        note.Gist.ShouldNotContain(DefaultHost);
        note.Topic.ShouldNotContain(DefaultHost);
    }

    [Test]
    public async Task A_reply_to_the_owner_becomes_a_reply_note()
    {
        _rig.Server.Add(Note(1, replyTo: OwnId));

        await _rig.RunAsync();

        var reference = (await RefsAsync()).Single();
        reference.ChatContext.ShouldBe(ChatContext.Reply);
        reference.Subject.ShouldBe(DefaultHost);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_like_a_boost_a_follow_a_poll_and_a_followed_users_post_make_no_reference_and_no_note()
    {
        _rig.Server.HonoursTypes = false;
        var types = new[] { "favourite", "reblog", "follow", "follow_request", "poll", "status", "update", "quote", "moderation_warning", "unknown_type" };
        for (var index = 0; index < types.Length; index++)
        {
            _rig.Server.Add(Note(index + 1, types[index]));
        }

        await _rig.RunAsync();

        (await RefsAsync()).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
        _rig.Distiller.Messages.ShouldBeEmpty();
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(types.Length));
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_mention_the_owner_made_of_himself_makes_no_reference()
    {
        _rig.Server.Add(MastodonTestJson.NotificationNode(Id(1), statusId: StatusId(1), accountId: OwnId, created: Iso(Start.AddHours(-1))));

        await _rig.RunAsync();

        (await RefsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_pass_does_not_duplicate_a_note()
    {
        _rig.Server.Add(Note(1));

        await _rig.RunAsync();
        await _rig.RunAsync();

        (await RefsAsync()).Count.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_cursor_row_is_stored_after_the_references()
    {
        _rig.Server.Add(Note(1));

        await _rig.RunAsync(inner => new FailOnceMessageRepository(inner, FailOnceMessageRepository.Target.FirstRefAdd));

        (await CursorsAsync()).ShouldBeEmpty();
        (await RefsAsync()).ShouldBeEmpty();
        await _rig.RunAsync();
        (await RefsAsync()).Single().ExternalId.ShouldBe(ExternalId(1));
        var cursor = (await CursorsAsync()).Single();
        cursor.CursorKind.ShouldBe(ChatCursorKind.NotificationList);
        cursor.LastTs.ShouldBe(Id(1));
    }

    [Test]
    public async Task A_pass_that_fails_midway_keeps_the_old_cursor()
    {
        _rig.Server.Add(Note(1));
        await _rig.RunAsync();
        _rig.Server.Add(Note(2));

        await _rig.RunAsync(inner => new FailOnceMessageRepository(inner, FailOnceMessageRepository.Target.FirstRefAdd));

        (await ReadAccountAsync()).LastError.ShouldBe(nameof(MessageStorageException));
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(1));
        await _rig.RunAsync();
        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([ExternalId(1), ExternalId(2)]);
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(2));
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task Fifty_one_new_mentions_take_two_passes_in_order()
    {
        _rig.Server.Add(Note(1));
        await _rig.RunAsync();
        _rig.AddMentions(2, PassCap + 2);

        await _rig.RunAsync();

        (await RefsAsync()).Count.ShouldBe(PassCap + 1);
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(PassCap + 1));
        await _rig.RunAsync();
        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe(
            Enumerable.Range(1, PassCap + 2).Select(ExternalId).Order(StringComparer.Ordinal).ToList());
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(PassCap + 2));
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(PassCap + 2);
    }

    [Test]
    public async Task An_account_removed_during_the_read_stops_without_cursors()
    {
        _rig.Server.Add(Note(1));
        _rig.Server.DuringList = _ =>
        {
            using var context = TestDatabase.CreateContext();
            context.SourceAccounts.Where(account => account.Id == AccountId).ExecuteDeleteAsync().GetAwaiter().GetResult();
        };

        await _rig.RunAsync();

        (await RefsAsync()).ShouldBeEmpty();
        (await CursorsAsync()).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_401_marks_the_account_as_needing_a_new_token_and_writes_sign_in_required()
    {
        _rig.Server.Add(Note(1));
        _rig.Server.Handler.Enqueue(FakeMastodonServer.ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Unauthorized));

        await _rig.RunAsync();

        var account = await ReadAccountAsync();
        account.NeedsSignIn.ShouldBeTrue();
        account.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        (await RefsAsync()).ShouldBeEmpty();
        (await CursorsAsync()).ShouldBeEmpty();
        var requestsBefore = _rig.Server.Handler.Requests.Count;
        await _rig.RunAsync();
        _rig.Server.Handler.Requests.Count.ShouldBe(requestsBefore);
    }

    [Test]
    public async Task A_403_writes_mastodon_unavailable_and_keeps_the_cursor()
    {
        _rig.Server.Add(Note(1));
        await _rig.RunAsync();
        _rig.Server.Add(Note(2));
        _rig.Server.Handler.Enqueue(FakeMastodonServer.ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));

        await _rig.RunAsync();

        var account = await ReadAccountAsync();
        account.LastError.ShouldBe(SourceAccountErrors.MastodonUnavailable);
        account.NeedsSignIn.ShouldBeFalse();
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(1));
        (await RefsAsync()).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_429_in_a_first_read_writes_mastodon_rate_limited_keeps_what_was_read_and_no_cursor_id()
    {
        _rig.AddMentions(1, PageSize);
        _rig.Server.Handler.Enqueue(
            FakeMastodonServer.ListPath,
            FakeMastodonAnswer.Json("[" + string.Join(",", Enumerable.Range(1, PageSize).Reverse().Select(number => Note(number).ToJsonString())) + "]"));
        _rig.Server.Handler.Enqueue(FakeMastodonServer.ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.TooManyRequests));

        await _rig.RunAsync();

        (await ReadAccountAsync()).LastError.ShouldBe(SourceAccountErrors.MastodonRateLimited);
        (await RefsAsync()).Count.ShouldBe(PageSize);
        (await CursorsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_fake_server_saw_only_get_requests_to_the_four_paths()
    {
        _rig.Server.Add(Note(1));
        await _rig.RunAsync();
        await _rig.RunAsync();

        _rig.Server.Handler.Requests.ShouldNotBeEmpty();
        _rig.Server.Handler.Requests.ShouldAllBe(request => request.HttpMethod == HttpMethod.Get);
        _rig.Server.Violations.ShouldBeEmpty();
        _rig.Server.Handler.Requests.ShouldAllBe(request => request.Uri.Host == DefaultHost && request.AuthorizationParameter == Token);
    }
}
