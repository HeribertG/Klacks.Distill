// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.HackerNewsPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A real pass over a Hacker News account on the test database: the real pipeline, chat pass and Hacker News reader against the
/// in-memory API. Template notes (notify-only without preview) show what a note carries: the sender and the title of the owner's
/// story, or the site label for a reply to his comment. Only a direct reply of someone else ever becomes a reference.
/// </summary>
[TestFixture]
public class HackerNewsPipelineTests
{
    private const string SiteLabel = "Hacker News";

    private HackerNewsPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new HackerNewsPipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_reply_to_a_story_becomes_one_reply_note_with_the_title()
    {
        _rig.AddStoryWithReplies(1, 1);

        await _rig.RunAsync();

        var reference = (await RefsAsync()).Single();
        reference.Platform.ShouldBe(MessagePlatform.HackerNews);
        reference.ExternalId.ShouldBe(ExternalId(1));
        reference.ChatContext.ShouldBe(ChatContext.Reply);
        reference.SenderName.ShouldBe(Other);
        reference.Subject.ShouldBe(Title);
        reference.ExcludedFromAi.ShouldBeTrue();
        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        note.Topic.ShouldContain(Other);
        note.Gist.ShouldContain(Title);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_reply_to_an_own_comment_becomes_a_reply_note_with_the_site_label()
    {
        _rig.AddOwnComment(OwnComment, OtherStory, kids: ReplyId(1));
        _rig.AddReply(1, parent: OwnComment);

        await _rig.RunAsync();

        var reference = (await RefsAsync()).Single();
        reference.ExternalId.ShouldBe(ExternalId(1, OwnComment));
        reference.ChatContext.ShouldBe(ChatContext.Reply);
        reference.Subject.ShouldBe(SiteLabel);
    }

    [Test]
    public async Task Own_replies_deleted_dead_and_grandchild_comments_make_no_reference()
    {
        _rig.AddStory(kids: [ReplyId(1), ReplyId(2), ReplyId(3), ReplyId(4)]);
        _rig.AddReply(1, by: _rig.Owner);
        _rig.AddReply(2, deleted: true);
        _rig.AddReply(3, dead: true);
        _rig.AddReply(4, kids: [ReplyId(5)]);
        _rig.AddReply(5, parent: ReplyId(4), by: "carl");

        await _rig.RunAsync();

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([ExternalId(4)]);
        _rig.Server.Handler.Paths.ShouldNotContain(FakeHackerNewsHttpHandler.ItemPath(ReplyId(5).ToString()));
    }

    [Test]
    public async Task A_second_pass_adds_nothing()
    {
        _rig.AddStoryWithReplies(1, 2);

        await _rig.RunAsync();
        await _rig.RunAsync();

        (await RefsAsync()).Count.ShouldBe(2);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(2);
    }

    [Test]
    public async Task A_new_reply_after_the_first_pass_is_taken_by_the_next_pass()
    {
        _rig.AddStoryWithReplies(1, 1);
        await _rig.RunAsync();
        _rig.AddStoryWithReplies(1, 2);

        await _rig.RunAsync();

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([ExternalId(1), ExternalId(2)]);
        (await CursorsAsync()).Single().LastTs.ShouldBe(ReplyId(2).ToString());
    }

    [Test]
    public async Task The_cursor_is_stored_after_the_references()
    {
        _rig.AddStoryWithReplies(1, 1);

        await _rig.RunAsync(inner => new FailOnceMessageRepository(inner, FailOnceMessageRepository.Target.FirstRefAdd));

        (await CursorsAsync()).ShouldBeEmpty();
        (await RefsAsync()).ShouldBeEmpty();
        await _rig.RunAsync();
        (await RefsAsync()).Single().ExternalId.ShouldBe(ExternalId(1));
        var cursor = (await CursorsAsync()).Single();
        cursor.CursorKind.ShouldBe(ChatCursorKind.NotificationList);
        cursor.LastTs.ShouldBe(ReplyId(1).ToString());
    }

    [Test]
    public async Task A_failure_midway_keeps_the_old_cursor()
    {
        _rig.AddStoryWithReplies(1, 1);
        await _rig.RunAsync();
        _rig.AddStoryWithReplies(1, 2);

        await _rig.RunAsync(inner => new FailOnceMessageRepository(inner, FailOnceMessageRepository.Target.FirstRefAdd));

        (await ReadAccountAsync()).LastError.ShouldBe(nameof(MessageStorageException));
        (await CursorsAsync()).Single().LastTs.ShouldBe(ReplyId(1).ToString());
        await _rig.RunAsync();
        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([ExternalId(1), ExternalId(2)]);
        (await CursorsAsync()).Single().LastTs.ShouldBe(ReplyId(2).ToString());
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_failed_reply_request_keeps_the_old_cursor_and_writes_hacker_news_unavailable()
    {
        _rig.AddStoryWithReplies(1, 1);
        await _rig.RunAsync();
        _rig.AddStoryWithReplies(1, 2);
        _rig.Server.Handler.Answer(FakeHackerNewsHttpHandler.ItemPath(ReplyId(2).ToString()), FakeMastodonAnswer.WithStatus(HttpStatusCode.InternalServerError));

        await _rig.RunAsync();

        var account = await ReadAccountAsync();
        account.LastError.ShouldBe(SourceAccountErrors.HackerNewsUnavailable);
        account.NeedsSignIn.ShouldBeFalse();
        (await CursorsAsync()).Single().LastTs.ShouldBe(ReplyId(1).ToString());
        (await RefsAsync()).Count.ShouldBe(1);
    }

    [Test]
    public async Task An_account_removed_during_the_read_stops_without_cursors()
    {
        _rig.AddStoryWithReplies(1, 1);
        _rig.Server.DuringRequest = _ =>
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
    public async Task A_vanished_user_writes_user_gone()
    {
        _rig.AddStoryWithReplies(1, 1);
        _rig.Server.RemoveUser();

        await _rig.RunAsync();

        var account = await ReadAccountAsync();
        account.LastError.ShouldBe(SourceAccountErrors.HackerNewsUserGone);
        account.NeedsSignIn.ShouldBeFalse();
        (await RefsAsync()).ShouldBeEmpty();
        (await CursorsAsync()).ShouldBeEmpty();
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.TooManyRequests)]
    public async Task The_account_is_never_marked_as_needing_sign_in(HttpStatusCode status)
    {
        _rig.AddStoryWithReplies(1, 1);
        _rig.Server.Handler.Answer(FakeHackerNewsHttpHandler.UserPath(_rig.Owner), FakeMastodonAnswer.WithStatus(status));

        await _rig.RunAsync();
        await _rig.RunAsync();

        var account = await ReadAccountAsync();
        account.NeedsSignIn.ShouldBeFalse();
        account.LastError.ShouldBe(SourceAccountErrors.HackerNewsUnavailable);
        _rig.Server.Handler.Paths.Count(path => path == FakeHackerNewsHttpHandler.UserPath(_rig.Owner)).ShouldBe(2);
    }

    [Test]
    public async Task The_fake_server_saw_only_gets_to_the_two_templates_on_the_fixed_host()
    {
        _rig.AddStoryWithReplies(1, 2);
        await _rig.RunAsync();
        await _rig.RunAsync();

        _rig.Server.Handler.Requests.ShouldNotBeEmpty();
        _rig.Server.Violations.ShouldBeEmpty();
        _rig.Server.Handler.Requests.ShouldAllBe(request =>
            request.HttpMethod == HttpMethod.Get
            && request.Uri.Host == FakeHackerNewsHttpHandler.ApiHost
            && request.AuthorizationScheme == null
            && !request.Headers.ContainsKey("Cookie"));
    }
}
