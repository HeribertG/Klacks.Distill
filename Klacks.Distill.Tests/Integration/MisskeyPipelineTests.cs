// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.MisskeyPipelineRig;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A real pass over a Misskey account on the test database: the real pipeline, chat pass and Misskey reader against the in-memory
/// server behind the application's own guard. Template notes (notify-only without preview) show what a note carries; only a mention,
/// a reply, a quote, a direct note and a 1:1 chat message ever become a reference, a second pass adds nothing, a failed pass keeps the
/// old cursor, a refused token marks the account, a chat that the role forbids leaves the notifications intact, two servers are two
/// accounts with their own cursors, and every list request the server saw had exactly the allowed shape.
/// </summary>
[TestFixture]
public class MisskeyPipelineTests
{
    private const string NotificationRowKey = "";
    private const string ChatRowKey = MisskeyDefaults.ChatCursorKey;
    private const string RoomId = "9r00000001";
    private const int PageSize = MisskeyDefaults.PageSize;

    private static readonly string[] NoiseTypes =
        ["reaction", "renote", "follow", "followRequestAccepted", "pollEnded", "achievementEarned", "chatRoomInvitationReceived", "app", "unknownWord"];

    private MisskeyPipelineRig _rig = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _rig = new MisskeyPipelineRig();
        await _rig.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false);
    }

    [TearDown]
    public void TearDown() => _rig.Dispose();

    [Test]
    public async Task A_mention_a_reply_a_quote_a_direct_note_and_a_chat_message_become_five_notes_with_their_contexts()
    {
        _rig.Add(1, "mention");
        _rig.Add(2, "reply");
        _rig.Add(3, "quote");
        _rig.Add(4, "mention", visibility: "specified");
        _rig.AddChat(5);

        var result = await _rig.RunAsync();

        result.Notified.ShouldBe(5);
        var references = await RefsAsync();
        references.Select(reference => reference.ExternalId).ShouldBe(
            [ChatExternalId(5), NoteExternalId(1), NoteExternalId(2), NoteExternalId(3), NoteExternalId(4)]);
        references.Select(reference => reference.ChatContext).ShouldBe(
            [ChatContext.DirectMessage, ChatContext.Mention, ChatContext.Reply, ChatContext.Mention, ChatContext.DirectMessage]);
        references.ShouldAllBe(reference => reference.Platform == MessagePlatform.Misskey && reference.Subject == string.Empty
            && reference.ExcludedFromAi);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(5);
        (await ReadAccountAsync()).LastError.ShouldBeNull();
        var cursors = await CursorsAsync();
        cursors.Select(cursor => (cursor.ConversationId, cursor.LastTs)).ShouldBe([(NotificationRowKey, Id(4)), (ChatRowKey, ChatId(5))]);
    }

    [Test]
    public async Task Reactions_renotes_follows_and_room_messages_make_no_reference()
    {
        for (var index = 0; index < NoiseTypes.Length; index++)
        {
            _rig.Host.Lists.Add(Notification(index + 1, NoiseTypes[index]));
        }

        _rig.Host.Lists.Add(MisskeyTestJson.NotificationNode(
            Id(NoiseTypes.Length + 1), "mention",
            MisskeyTestJson.NoteNode(NoteId(NoiseTypes.Length + 1), userId: MisskeyPipelineRig.OwnId, created: Iso(Start.AddHours(-1)))));
        _rig.Host.Lists.AddChat(ChatMessage(1, toRoomId: RoomId));
        _rig.Host.Lists.AddChat(MisskeyTestJson.ChatMessageNode(ChatId(2), MisskeyPipelineRig.OwnId, created: Iso(Start.AddHours(-1))));

        await _rig.RunAsync();

        (await RefsAsync()).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
        _rig.Distiller.Messages.ShouldBeEmpty();
        _rig.Host.NoteRequests.ShouldBeEmpty();
        _rig.Host.MessageRequests.ShouldBeEmpty();
        (await ReadAccountAsync()).LastError.ShouldBeNull();
        (await CursorsAsync()).Single(cursor => cursor.ConversationId == NotificationRowKey).LastTs.ShouldBe(Id(NoiseTypes.Length + 1));
        _rig.Server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_pass_adds_nothing()
    {
        _rig.Add(1);
        _rig.AddChat(2);

        await _rig.RunAsync();
        await _rig.RunAsync();

        (await RefsAsync()).Count.ShouldBe(2);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.CountAsync()).ShouldBe(2);
    }

    [Test]
    public async Task A_failure_midway_keeps_the_old_cursor()
    {
        _rig.Add(1);
        await _rig.RunAsync();
        _rig.Add(2);

        await _rig.RunAsync(inner => new FailOnceMessageRepository(inner, FailOnceMessageRepository.Target.FirstRefAdd));

        (await ReadAccountAsync()).LastError.ShouldBe(nameof(MessageStorageException));
        (await CursorsAsync()).Single(cursor => cursor.ConversationId == NotificationRowKey).LastTs.ShouldBe(Id(1));
        await _rig.RunAsync();
        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([NoteExternalId(1), NoteExternalId(2)]);
        (await CursorsAsync()).Single(cursor => cursor.ConversationId == NotificationRowKey).LastTs.ShouldBe(Id(2));
        (await ReadAccountAsync()).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_revoked_token_marks_the_account_as_needing_sign_in()
    {
        _rig.Add(1);
        _rig.Host.Handler.Enqueue(FakeMisskeyServer.ListPath, FakeHttpAnswer.WithStatus(HttpStatusCode.Unauthorized));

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
    public async Task A_chat_disabled_by_role_still_delivers_notifications()
    {
        _rig.Add(1);
        _rig.AddChat(2);
        _rig.Host.Handler.On(FakeMisskeyServer.ChatPath, _ => FakeHttpAnswer.WithStatus(HttpStatusCode.Forbidden));

        await _rig.RunAsync();
        _rig.Add(3);
        await _rig.RunAsync();

        (await RefsAsync()).Select(reference => reference.ExternalId).ShouldBe([NoteExternalId(1), NoteExternalId(3)]);
        var account = await ReadAccountAsync();
        account.LastError.ShouldBeNull();
        account.NeedsSignIn.ShouldBeFalse();
        (await CursorsAsync()).Select(cursor => cursor.ConversationId).ShouldBe([NotificationRowKey]);
        _rig.Host.ChatRequests.Count.ShouldBe(2);
        _rig.Server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task Two_servers_are_two_accounts_with_separate_cursors()
    {
        await _rig.SeedAccountAsync(SourceProcessingMode.NotifyOnly, previewEnabled: false, host: SecondHost, id: SecondAccountId);
        var second = _rig.Server.Host(SecondHost);
        _rig.Add(1);
        _rig.Add(2);
        _rig.Add(3, host: second);

        await _rig.RunAsync();

        var references = await RefsAsync();
        references.Where(reference => reference.SourceAccountId == AccountId).Select(reference => reference.ExternalId)
            .ShouldBe([NoteExternalId(1), NoteExternalId(2)]);
        references.Where(reference => reference.SourceAccountId == SecondAccountId).Select(reference => reference.ExternalId)
            .ShouldBe([NoteExternalId(3)]);
        var cursors = await CursorsAsync();
        cursors.Single(cursor => cursor.SourceAccountId == AccountId && cursor.ConversationId == NotificationRowKey).LastTs.ShouldBe(Id(2));
        cursors.Single(cursor => cursor.SourceAccountId == SecondAccountId && cursor.ConversationId == NotificationRowKey).LastTs.ShouldBe(Id(3));
        (await ReadAccountAsync(SecondAccountId)).LastError.ShouldBeNull();
        _rig.Host.ListRequests.ShouldNotBeEmpty();
        second.ListRequests.ShouldNotBeEmpty();
        _rig.Server.Violations.ShouldBeEmpty();
    }

    [Test]
    public async Task Every_list_body_the_server_saw_carried_mark_as_read_false()
    {
        _rig.AddMentions(1, 2 * PageSize + 10);
        _rig.AddChat(2 * PageSize + 20);
        await _rig.RunAsync();
        _rig.Add(2 * PageSize + 11);
        await _rig.RunAsync();

        var lists = _rig.Host.ListRequests;
        lists.Count.ShouldBeGreaterThan(1);
        string[] allowedKeys = ["limit", "markAsRead", "includeTypes", "sinceId", "untilId"];
        foreach (var request in lists)
        {
            using var body = JsonDocument.Parse(request.Body);
            var root = body.RootElement;
            root.GetProperty("markAsRead").ValueKind.ShouldBe(JsonValueKind.False);
            root.GetProperty("includeTypes").EnumerateArray().Select(type => type.GetString()).ShouldBe(["mention", "reply", "quote"]);
            root.GetProperty("limit").GetInt32().ShouldBe(PageSize);
            root.EnumerateObject().Select(property => property.Name).ShouldAllBe(name => allowedKeys.Contains(name));
        }

        _rig.Host.ChatRequests.ShouldAllBe(request => request.Body.Contains("\"room\":false", StringComparison.Ordinal));
        _rig.Server.Requests.ShouldAllBe(request => request.HttpMethod == HttpMethod.Post && request.Uri.Host == DefaultHost
            && request.AuthorizationScheme == StrictMisskeyServer.BearerScheme && request.AuthorizationParameter == Token);
        _rig.Server.Violations.ShouldBeEmpty();
    }
}
