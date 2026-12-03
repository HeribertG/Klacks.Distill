// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Misskey;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The trust boundary of the chat history: only a 1:1 message from someone else is a direct message; own messages and room messages
/// are noise, a malformed one is dropped and counted.
/// </summary>
[TestFixture]
public class MisskeyChatMapperTests
{
    private const string Own = MisskeyTestJson.OwnUserId;

    [Test]
    public void A_chat_message_from_someone_else_is_a_direct_message_with_its_own_id_twice()
    {
        var page = Page(MisskeyTestJson.ChatMessageNode("9c00000001", text: "Hi owner"));

        var item = page.Items.Single();
        item.Kind.ShouldBe(NetworkNotificationKind.DirectMessage);
        item.Id.ShouldBe("9c00000001");
        item.ItemId.ShouldBe("9c00000001");
        item.Text.ShouldBe("Hi owner");
        item.SenderName.ShouldBe("Alice");
        item.SenderAddress.ShouldBe("@alice");
        item.CreatedUtc.ShouldBe(new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc));
        page.Dropped.ShouldBe(0);
    }

    [Test]
    public void Chat_room_messages_and_own_chat_messages_are_dropped_as_noise_without_counting()
    {
        var page = Page(
            MisskeyTestJson.ChatMessageNode("9c00000001", fromUserId: Own),
            MisskeyTestJson.ChatMessageNode("9c00000002", toRoomId: "9r00000001"),
            MisskeyTestJson.ChatMessageNode("9c00000003"));

        page.Items.Select(item => item.Id).ShouldBe(["9c00000003"]);
        page.Dropped.ShouldBe(0);
        page.SeenIds.ShouldBe(["9c00000001", "9c00000002", "9c00000003"]);
        page.RawCount.ShouldBe(3);
    }

    [Test]
    public void A_bad_id_or_date_or_sender_drops_the_item_and_counts_it()
    {
        var page = Page(
            MisskeyTestJson.ChatMessageNode("short"),
            MisskeyTestJson.ChatMessageNode("9c00000002", fromUserId: "bad id"),
            MisskeyTestJson.ChatMessageNode("9c00000003", created: "not a date"),
            MisskeyTestJson.ChatMessageNode("9c00000004", created: null),
            MisskeyTestJson.ChatMessageNode("9c00000005", fromUser: MisskeyTestJson.UserNode(username: null)),
            MisskeyTestJson.ChatMessageNode("9c00000006"));

        page.Items.Select(item => item.Id).ShouldBe(["9c00000006"]);
        page.Dropped.ShouldBe(5);
        page.SeenIds.ShouldBe(["9c00000002", "9c00000003", "9c00000004", "9c00000005", "9c00000006"]);
    }

    [Test]
    public void A_message_with_a_file_and_no_text_gets_a_preview_label()
    {
        var page = Page(
            MisskeyTestJson.ChatMessageNode("9c00000001", text: null, withFile: true),
            MisskeyTestJson.ChatMessageNode("9c00000002", text: "Look", withFile: true),
            MisskeyTestJson.ChatMessageNode("9c00000003", text: null));

        page.Items.Select(item => item.ContentLabel).ShouldBe([NotifyPreviewLabels.File, null, null]);
        page.Items[0].Text.ShouldBeEmpty();
    }

    [Test]
    public void The_text_is_cleaned_and_capped_and_a_bot_is_marked()
    {
        var page = Page(
            MisskeyTestJson.ChatMessageNode("9c00000001", text: "A\u0000B" + new string('x', 25000), fromUser: MisskeyTestJson.UserNode(isBot: true)));

        var item = page.Items.Single();
        item.Text.Length.ShouldBe(3000);
        item.Text.ShouldStartWith("AB");
        item.IsFromBot.ShouldBeTrue();
    }

    [TestCase("{}")]
    [TestCase("\"text\"")]
    [TestCase("null")]
    public void An_answer_that_is_not_an_array_is_not_a_page(string json)
    {
        MisskeyChatMapper.MapPage(JsonDocument.Parse(json).RootElement, Own).ShouldBeNull();
    }

    [Test]
    public void A_shown_message_is_mapped_like_a_history_message()
    {
        var item = MisskeyChatMapper.Map(
            JsonDocument.Parse(MisskeyTestJson.ChatMessageNode("9c00000001").ToJsonString()).RootElement, Own, out var dropped)!;

        dropped.ShouldBeFalse();
        item.Id.ShouldBe("9c00000001");
        item.Kind.ShouldBe(NetworkNotificationKind.DirectMessage);
    }

    private static MisskeyChatPage Page(params JsonNode[] messages) =>
        MisskeyChatMapper.MapPage(JsonDocument.Parse(MisskeyTestJson.Chat(messages)).RootElement, Own)!;
}
