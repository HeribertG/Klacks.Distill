// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.DiscoursePipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A real pass over a Discourse account on the test database: the real pipeline, chat pass and Discourse reader against the in-memory
/// forum. Template notes (notify-only without preview) show what a note carries; only the four addressed notification types ever become
/// a reference, a second pass adds nothing, a failed pass keeps the old cursor, a refused key marks the account, two forums are two
/// accounts with their own cursors, and every list request the forum saw had exactly the allowed shape.
/// </summary>
[TestFixture]
public class DiscoursePipelineTests
{
    private const int OtherNotificationTypeLiked = 5;
    private const int OtherNotificationTypeGrantedBadge = 12;
    private const int OtherNotificationTypePosted = 9;
    private const int OtherNotificationTypeEdited = 11;
    private const int OtherNotificationTypeInvitedToTopic = 13;
    private const int OtherNotificationTypeGroupMentioned = 15;
    private const int PageSize = DiscourseDefaults.PageSize;
    private const int PassCap = DiscourseDefaults.MaxNewMessagesPerPass;

    private DiscoursePipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new DiscoursePipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_mention_a_reply_a_quote_and_a_private_message_become_four_notes_with_their_contexts()
    {
        _rig.Add(1, DiscourseNotificationTypes.Mentioned);
        _rig.Add(2, DiscourseNotificationTypes.Replied);
        _rig.Add(3, DiscourseNotificationTypes.Quoted);
        _rig.Add(4, DiscourseNotificationTypes.PrivateMessage);

        var result = await _rig.RunAsync();

        result.Notified.ShouldBe(4);
        var references = await RefsAsync();
        references.Select(reference => reference.ExternalId).ShouldBe(Enumerable.Range(1, 4).Select(PostId).ToList());
        references.Select(reference => reference.ChatContext).ShouldBe(
            [ChatContext.Mention, ChatContext.Reply, ChatContext.Mention, ChatContext.DirectMessage]);
        references.ShouldAllBe(reference => reference.Platform == MessagePlatform.Discourse && reference.SenderName == Author
            && reference.SenderAddress == Author && reference.Subject == TopicTitle && reference.ExcludedFromAi);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(4);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(4));
    }

    [Test]
    public async Task Likes_badges_posted_edited_invitations_and_group_mentions_make_no_reference()
    {
        var types = new[]
        {
            OtherNotificationTypeLiked, OtherNotificationTypeGrantedBadge, OtherNotificationTypePosted, OtherNotificationTypeEdited,
            OtherNotificationTypeInvitedToTopic, OtherNotificationTypeGroupMentioned,
        };
        for (var index = 0; index < types.Length; index++)
        {
            _rig.Forum.Add(Note(index + 1, types[index]));
        }

        await _rig.RunAsync();

        (await RefsAsync()).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
        _rig.Distiller.Messages.ShouldBeEmpty();
        _rig.Forum.PostRequests.ShouldBeEmpty();
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(types.Length));
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_second_pass_adds_nothing()
    {
        _rig.Add(1);

        await _rig.RunAsync();
        await _rig.RunAsync();

        (await RefsAsync()).Count.ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task More_than_one_pass_worth_of_mentions_take_two_passes_in_order()
    {
        _rig.Add(1);
        await _rig.RunAsync();
        _rig.AddMentions(2, PassCap + 2);

        await _rig.RunAsync();

        (await RefsAsync()).Count.ShouldBe(PassCap + 1);
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(PassCap + 1));
        await _rig.RunAsync();
        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe(
            Enumerable.Range(1, PassCap + 2).Select(PostId).Order(StringComparer.Ordinal).ToList());
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(PassCap + 2));
    }

    [Test]
    public async Task A_failure_midway_keeps_the_old_cursor()
    {
        _rig.Add(1);
        await _rig.RunAsync();
        _rig.Add(2);

        await _rig.RunAsync(inner => new FailOnceMessageRepository(inner, FailOnceMessageRepository.Target.FirstRefAdd));

        (await ReadAccountAsync()).LastError.ShouldBe(nameof(MessageStorageException));
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(1));
        await _rig.RunAsync();
        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([PostId(1), PostId(2)]);
        (await CursorsAsync()).Single().LastTs.ShouldBe(Id(2));
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_revoked_key_marks_the_account_as_needing_sign_in()
    {
        _rig.Add(1);
        _rig.Forum.Handler.Enqueue(
            FakeDiscourseForum.ListPath, FakeDiscourseForum.Status(HttpStatusCode.Forbidden, DiscourseTestJson.Forbidden("invalid_access")));

        await _rig.RunAsync();

        var account = await ReadAccountAsync();
        account.NeedsSignIn.ShouldBeTrue();
        account.LastError.ShouldBe(SourceAccountErrors.SignInRequired);
        (await RefsAsync()).ShouldBeEmpty();
        (await CursorsAsync()).ShouldBeEmpty();
        var requestsBefore = _rig.Server.Requests.Count;
        await _rig.RunAsync();
        _rig.Server.Requests.Count.ShouldBe(requestsBefore);
    }

    [Test]
    public async Task Two_forums_are_two_accounts_with_separate_cursors()
    {
        await _rig.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false, host: SecondHost, id: SecondAccountId);
        var second = _rig.Server.Forum(SecondHost);
        _rig.Add(1);
        _rig.Add(2);
        _rig.Add(3, forum: second);

        await _rig.RunAsync();

        var references = await RefsAsync();
        references.Where(reference => reference.SourceAccountId == AccountId).Select(reference => reference.ExternalId)
            .ShouldBe([PostId(1), PostId(2)]);
        references.Where(reference => reference.SourceAccountId == SecondAccountId).Select(reference => reference.ExternalId)
            .ShouldBe([PostId(3)]);
        var cursors = await CursorsAsync();
        cursors.Count.ShouldBe(2);
        cursors.Single(cursor => cursor.SourceAccountId == AccountId).LastTs.ShouldBe(Id(2));
        cursors.Single(cursor => cursor.SourceAccountId == SecondAccountId).LastTs.ShouldBe(Id(3));
        (await ReadAccountAsync(SecondAccountId)).LastError.ShouldBeNull();
        _rig.Forum.ListRequests.ShouldNotBeEmpty();
        second.ListRequests.ShouldNotBeEmpty();
    }

    [Test]
    public async Task Every_list_request_the_server_saw_carried_silent_true_and_no_recent()
    {
        _rig.AddMentions(1, 2 * PageSize + 10);
        await _rig.RunAsync();
        _rig.Add(2 * PageSize + 11);
        await _rig.RunAsync();

        var lists = _rig.Forum.ListRequests;
        lists.Count.ShouldBeGreaterThan(1);
        lists.ShouldAllBe(request => request.Query["silent"] == "true" && request.Query["limit"] == PageSize.ToString()
            && request.Query["filter_by_types"] == DiscourseNotificationTypes.FilterValue);
        string[] allowedKeys = ["silent", "limit", "filter_by_types", "offset"];
        string[] allowedOffsets = ["0", "60", "120"];
        lists.SelectMany(request => request.Query.Keys).ShouldAllBe(key => allowedKeys.Contains(key));
        lists.Select(request => request.Query.GetValueOrDefault("offset", "0")).ShouldAllBe(offset => allowedOffsets.Contains(offset));
        _rig.Server.Requests.ShouldAllBe(request => request.HttpMethod == HttpMethod.Get);
        _rig.Server.Requests.ShouldAllBe(request => request.Headers.ContainsKey("User-Api-Key") && request.Uri.Host == DefaultHost);
        _rig.Server.Violations.ShouldBeEmpty();
    }
}
