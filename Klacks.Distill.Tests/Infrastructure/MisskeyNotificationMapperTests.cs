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
/// The trust boundary of one Misskey notification list: which types are addressed, what is noise, what is malformed and counted, and
/// what is read from where.
/// </summary>
[TestFixture]
public class MisskeyNotificationMapperTests
{
    private const string TextMarker = "note-text-marker-77c1";
    private const string Own = MisskeyTestJson.OwnUserId;

    [Test]
    public void Mention_reply_and_quote_map_to_their_kinds()
    {
        var page = Page(
            MisskeyTestJson.NotificationNode("9a00000001", "mention", MisskeyTestJson.NoteNode("9n00000001")),
            MisskeyTestJson.NotificationNode("9a00000002", "reply", MisskeyTestJson.NoteNode("9n00000002")),
            MisskeyTestJson.NotificationNode("9a00000003", "quote", MisskeyTestJson.NoteNode("9n00000003")));

        page.Items.Select(item => item.Kind).ShouldBe(
            [NetworkNotificationKind.Mention, NetworkNotificationKind.Reply, NetworkNotificationKind.Mention]);
        page.Items.Select(item => item.Id).ShouldBe(["9a00000001", "9a00000002", "9a00000003"]);
        page.Items.Select(item => item.ItemId).ShouldBe(["9n00000001", "9n00000002", "9n00000003"]);
        page.Dropped.ShouldBe(0);
        page.RawCount.ShouldBe(3);
    }

    [TestCase("mention")]
    [TestCase("reply")]
    [TestCase("quote")]
    public void Specified_notes_are_direct_messages(string type)
    {
        var page = Page(MisskeyTestJson.NotificationNode("9a00000001", type, MisskeyTestJson.NoteNode("9n00000001", visibility: "specified")));

        page.Items.Single().Kind.ShouldBe(NetworkNotificationKind.DirectMessage);
    }

    [TestCase("reaction")]
    [TestCase("renote")]
    [TestCase("follow")]
    [TestCase("note")]
    [TestCase("pollEnded")]
    [TestCase("achievementEarned")]
    [TestCase("chatRoomInvitationReceived")]
    [TestCase("pollVote")]
    [TestCase("unknown-type")]
    public void Other_types_are_noise_and_not_counted(string type)
    {
        var page = Page(MisskeyTestJson.NotificationNode("9a00000001", type, MisskeyTestJson.NoteNode("9n00000001")));

        page.Items.ShouldBeEmpty();
        page.Dropped.ShouldBe(0);
        page.SeenIds.ShouldBe(["9a00000001"]);
    }

    [Test]
    public void Own_notes_and_notifications_without_a_note_are_noise_and_not_counted()
    {
        var page = Page(
            MisskeyTestJson.NotificationNode("9a00000001", "mention", MisskeyTestJson.NoteNode("9n00000001", userId: Own)),
            MisskeyTestJson.NotificationNode("9a00000002", "mention"),
            MisskeyTestJson.NotificationNode("9a00000003", "mention", MisskeyTestJson.NoteNode("9n00000003")));

        page.Items.Select(item => item.Id).ShouldBe(["9a00000003"]);
        page.Dropped.ShouldBe(0);
        page.SeenIds.ShouldBe(["9a00000001", "9a00000002", "9a00000003"]);
        page.RawCount.ShouldBe(3);
    }

    [Test]
    public void A_bad_id_or_date_or_sender_drops_the_item_and_counts_it()
    {
        var page = Page(
            MisskeyTestJson.NotificationNode("short", "mention", MisskeyTestJson.NoteNode("9n00000001")),
            MisskeyTestJson.NotificationNode("9a00000002", "mention", MisskeyTestJson.NoteNode("bad id")),
            MisskeyTestJson.NotificationNode("9a00000003", "mention", MisskeyTestJson.NoteNode("9n00000003"), created: "not a date"),
            MisskeyTestJson.NotificationNode("9a00000004", "mention", MisskeyTestJson.NoteNode("9n00000004"), created: null),
            MisskeyTestJson.NotificationNode(
                "9a00000005", "mention", MisskeyTestJson.NoteNode("9n00000005", user: MisskeyTestJson.UserNode(username: "  "))),
            MisskeyTestJson.NotificationNode("9a00000006", "mention", MisskeyTestJson.NoteNode("9n00000006")));

        page.Items.Select(item => item.Id).ShouldBe(["9a00000006"]);
        page.Dropped.ShouldBe(5);
        page.SeenIds.ShouldBe(["9a00000002", "9a00000003", "9a00000004", "9a00000005", "9a00000006"]);
        page.RawCount.ShouldBe(6);
    }

    [Test]
    public void An_element_that_is_not_an_object_is_dropped_and_counted()
    {
        var root = JsonDocument.Parse("[1,\"x\",null]").RootElement;

        var page = MisskeyNotificationMapper.MapPage(root, Own)!;

        page.Items.ShouldBeEmpty();
        page.Dropped.ShouldBe(3);
        page.RawCount.ShouldBe(3);
    }

    [TestCase("{}")]
    [TestCase("\"text\"")]
    [TestCase("null")]
    public void An_answer_that_is_not_an_array_is_not_a_page(string json)
    {
        MisskeyNotificationMapper.MapPage(JsonDocument.Parse(json).RootElement, Own).ShouldBeNull();
    }

    [Test]
    public void The_page_keeps_the_answer_order_of_the_ids()
    {
        var page = Page(
            MisskeyTestJson.NotificationNode("9a00000009", "mention", MisskeyTestJson.NoteNode("9n00000009")),
            MisskeyTestJson.NotificationNode("9a00000002", "reaction"),
            MisskeyTestJson.NotificationNode("9a00000005", "mention", MisskeyTestJson.NoteNode("9n00000005")));

        page.SeenIds.ShouldBe(["9a00000009", "9a00000002", "9a00000005"]);
        page.Items.Select(item => item.Id).ShouldBe(["9a00000009", "9a00000005"]);
    }

    [Test]
    public void Cw_and_text_are_joined_cleaned_and_capped()
    {
        var item = MapOne(MisskeyTestJson.NoteNode("9n00000001", text: "Body " + TextMarker + "\u0000 end", cw: "Spo\u0007iler"));

        item.Text.ShouldBe("Spoiler\nBody " + TextMarker + " end");
        item.ToString().ShouldNotContain(TextMarker);
    }

    [Test]
    public void Text_without_a_content_warning_stays_alone_and_a_warning_without_text_stays_alone()
    {
        MapOne(MisskeyTestJson.NoteNode("9n00000001", text: "Only text")).Text.ShouldBe("Only text");
        MapOne(MisskeyTestJson.NoteNode("9n00000002", text: null, cw: "Only warning")).Text.ShouldBe("Only warning");
    }

    [Test]
    public void A_long_text_is_cut_to_three_thousand_characters()
    {
        var item = MapOne(MisskeyTestJson.NoteNode("9n00000001", text: new string('x', 25000)));

        item.Text.Length.ShouldBe(3000);
    }

    [Test]
    public void A_note_with_files_and_no_text_gets_a_preview_label()
    {
        var withoutText = MapOne(MisskeyTestJson.NoteNode("9n00000001", text: null, withFiles: true));
        var withText = MapOne(MisskeyTestJson.NoteNode("9n00000002", text: "Look", withFiles: true));
        var empty = MapOne(MisskeyTestJson.NoteNode("9n00000003", text: null));

        withoutText.Text.ShouldBeEmpty();
        withoutText.ContentLabel.ShouldBe(NotifyPreviewLabels.File);
        withText.ContentLabel.ShouldBeNull();
        empty.ContentLabel.ShouldBeNull();
    }

    [Test]
    public void A_local_sender_address_is_the_user_name_and_a_remote_one_carries_the_host()
    {
        var local = MapOne(MisskeyTestJson.NoteNode("9n00000001", user: MisskeyTestJson.UserNode(username: "alice")));
        var remote = MapOne(MisskeyTestJson.NoteNode("9n00000002", user: MisskeyTestJson.UserNode(username: "bob", host: "other.example")));

        local.SenderAddress.ShouldBe("@alice");
        remote.SenderAddress.ShouldBe("@bob@other.example");
    }

    [Test]
    public void The_sender_name_is_the_cleaned_display_name_else_the_user_name_and_is_capped()
    {
        var named = MapOne(MisskeyTestJson.NoteNode("9n00000001", user: MisskeyTestJson.UserNode(name: "Al​ice")));
        var unnamed = MapOne(MisskeyTestJson.NoteNode("9n00000002", user: MisskeyTestJson.UserNode(name: null, username: "carol")));
        var long_ = MapOne(MisskeyTestJson.NoteNode("9n00000003", user: MisskeyTestJson.UserNode(name: new string('n', 300))));

        named.SenderName.ShouldBe("Alice");
        unnamed.SenderName.ShouldBe("carol");
        long_.SenderName.Length.ShouldBe(80);
    }

    [Test]
    public void A_bot_is_marked()
    {
        MapOne(MisskeyTestJson.NoteNode("9n00000001", user: MisskeyTestJson.UserNode(isBot: true))).IsFromBot.ShouldBeTrue();
        MapOne(MisskeyTestJson.NoteNode("9n00000002")).IsFromBot.ShouldBeFalse();
    }

    [Test]
    public void The_time_is_read_as_utc_of_the_notification()
    {
        var node = MisskeyTestJson.NotificationNode(
            "9a00000001", "mention", MisskeyTestJson.NoteNode("9n00000001", created: "2026-01-01T00:00:00.000Z"),
            created: "2026-12-01T12:00:00+02:00");

        var item = Page(node).Items.Single();

        item.CreatedUtc.ShouldBe(new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc));
        item.CreatedUtc.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Test]
    public void A_shown_note_is_mapped_with_its_own_id_and_time_and_a_kind_from_its_shape()
    {
        var plain = MisskeyNotificationMapper.MapNote(Element(MisskeyTestJson.NoteNode("9n00000001")), Own, out var droppedPlain)!;
        var reply = MisskeyNotificationMapper.MapNote(Element(MisskeyTestJson.NoteNode("9n00000002", replyId: "9n00000001")), Own, out _)!;
        var direct = MisskeyNotificationMapper.MapNote(Element(MisskeyTestJson.NoteNode("9n00000003", visibility: "specified")), Own, out _)!;

        droppedPlain.ShouldBeFalse();
        plain.Id.ShouldBe("9n00000001");
        plain.ItemId.ShouldBe("9n00000001");
        plain.Kind.ShouldBe(NetworkNotificationKind.Mention);
        plain.CreatedUtc.ShouldBe(new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc));
        reply.Kind.ShouldBe(NetworkNotificationKind.Reply);
        direct.Kind.ShouldBe(NetworkNotificationKind.DirectMessage);
    }

    [Test]
    public void An_own_shown_note_is_not_mapped_and_not_counted_and_a_malformed_one_is_counted()
    {
        MisskeyNotificationMapper.MapNote(Element(MisskeyTestJson.NoteNode("9n00000001", userId: Own)), Own, out var ownDropped).ShouldBeNull();
        MisskeyNotificationMapper.MapNote(Element(MisskeyTestJson.NoteNode("bad")), Own, out var badDropped).ShouldBeNull();

        ownDropped.ShouldBeFalse();
        badDropped.ShouldBeTrue();
    }

    private static AddressedNotification MapOne(JsonObject note) =>
        Page(MisskeyTestJson.NotificationNode("9a00000001", "mention", note)).Items.Single();

    private static JsonElement Element(JsonObject node) => JsonDocument.Parse(node.ToJsonString()).RootElement;

    private static MisskeyNotificationPage Page(params JsonNode[] notifications) =>
        MisskeyNotificationMapper.MapPage(JsonDocument.Parse(MisskeyTestJson.List(notifications)).RootElement, Own)!;
}
