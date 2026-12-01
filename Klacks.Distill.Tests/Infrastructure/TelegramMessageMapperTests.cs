// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Shouldly;
using TL;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The reader boundary (design 6, Amendment A): from a Telegram message only metadata, the preview (when allowed) or a label key
/// leaves the mapper; the full text and every other text field of the message never do. Names and titles are cleaned, a numeric id
/// is never a name, and a marked negative id never becomes a peer.
/// </summary>
[TestFixture]
public class TelegramMessageMapperTests
{
    private const long Self = 1000;
    private const long Anna = 2000;
    private const long Group = 44;
    private const int TopicTopId = 2;
    private const string Marker = "other-field-marker-5d0e";
    private static readonly DateTime Sent = new(2026, 11, 27, 9, 30, 0, DateTimeKind.Utc);

    [Test]
    public void An_incoming_private_message_has_its_partner_as_sender_and_a_preview()
    {
        var info = TelegramMessageMapper.ToInfo(Text("Hallo, kommst du morgen?", fromId: null, peerUser: Anna), Self, NotificationReadMode.Preview)!;

        info.Id.ShouldBe(7);
        info.DateUtc.ShouldBe(Sent);
        info.DateUtc.Kind.ShouldBe(DateTimeKind.Utc);
        info.SenderUserId.ShouldBe(Anna);
        info.Outgoing.ShouldBeFalse();
        info.IsService.ShouldBeFalse();
        info.MentionsSelf.ShouldBeFalse();
        info.IsReply.ShouldBeFalse();
        info.Text.ShouldBe("Hallo, kommst du morgen?");
        info.ContentLabel.ShouldBeNull();
    }

    [Test]
    public void A_date_without_a_kind_is_read_as_utc()
    {
        var message = Text("x", fromId: Anna, peerUser: Anna);
        message.date = DateTime.SpecifyKind(Sent, DateTimeKind.Unspecified);

        var info = TelegramMessageMapper.ToInfo(message, Self, NotificationReadMode.Preview)!;

        info.DateUtc.ShouldBe(Sent);
        info.DateUtc.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Test]
    public void With_the_preview_off_no_text_leaves_the_mapper()
    {
        var info = TelegramMessageMapper.ToInfo(Text("secret text marker-91c2", fromId: Anna, peerUser: Anna), Self, NotificationReadMode.None)!;

        info.Text.ShouldBeEmpty();
        info.ContentLabel.ShouldBeNull();
        info.ToString().ShouldNotContain("marker-91c2");
    }

    [Test]
    public void A_long_text_with_surrogate_pairs_at_the_cut_leaves_as_the_shared_preview_of_at_most_280_characters()
    {
        var text = string.Concat(Enumerable.Repeat("\U0001F600", 2500));

        var info = TelegramMessageMapper.ToInfo(Text(text, fromId: Anna, peerUser: Anna), Self, NotificationReadMode.Preview)!;

        info.Text.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        info.Text.ShouldBe(NotifyPreview.Build(text));
        info.Text.ShouldEndWith(NotifyPreview.Ellipsis);
        text.ShouldStartWith(info.Text[..^NotifyPreview.Ellipsis.Length]);
        char.IsHighSurrogate(info.Text[^(NotifyPreview.Ellipsis.Length + 1)]).ShouldBeFalse();
    }

    [Test]
    public void Right_to_left_and_format_characters_are_handled_by_the_shared_preview_rule()
    {
        const string text = "‮abc​ def⁦ שלום";

        var info = TelegramMessageMapper.ToInfo(Text(text, fromId: Anna, peerUser: Anna), Self, NotificationReadMode.Preview)!;

        info.Text.ShouldBe(NotifyPreview.Build(text));
        info.Text.ShouldNotContain("‮");
        info.Text.ShouldNotContain("​");
        info.Text.ShouldContain("שלום");
    }

    [Test]
    public void An_outgoing_message_is_marked_his_own_and_has_him_as_sender_even_without_a_sender_field()
    {
        var withSender = Text("x", fromId: Self, peerUser: Anna);
        withSender.flags |= Message.Flags.out_;
        var withoutSender = Text("x", fromId: null, peerUser: Anna);
        withoutSender.flags |= Message.Flags.out_;

        TelegramMessageMapper.ToInfo(withSender, Self, NotificationReadMode.Preview)!.Outgoing.ShouldBeTrue();
        TelegramMessageMapper.ToInfo(withoutSender, Self, NotificationReadMode.Preview)!.SenderUserId.ShouldBe(Self);
    }

    [Test]
    public void A_message_from_himself_in_a_group_has_him_as_sender()
    {
        TelegramMessageMapper.ToInfo(Text("x", fromId: Self, peerUser: null), Self, NotificationReadMode.Preview)!.SenderUserId.ShouldBe(Self);
    }

    [Test]
    public void A_service_message_is_marked_as_one_and_keeps_nothing_of_its_action()
    {
        var service = new MessageService
        {
            id = 8, date = Sent, peer_id = new PeerChat { chat_id = Group }, from_id = new PeerUser { user_id = Anna },
            action = new MessageActionChatEditTitle { title = Marker },
        };

        var info = TelegramMessageMapper.ToInfo(service, Self, NotificationReadMode.Preview)!;

        info.Id.ShouldBe(8);
        info.IsService.ShouldBeTrue();
        info.SenderUserId.ShouldBe(Anna);
        info.Text.ShouldBeEmpty();
        info.ContentLabel.ShouldBeNull();
        info.MentionsSelf.ShouldBeFalse();
        info.IsReply.ShouldBeFalse();
    }

    [Test]
    public void A_mention_entity_naming_him_is_seen_from_metadata()
    {
        var mention = Text("@Self look", fromId: Anna, peerUser: null);
        mention.entities = [new MessageEntityMentionName { user_id = Self, offset = 0, length = 5 }];
        var other = Text("@Bob look", fromId: Anna, peerUser: null);
        other.entities = [new MessageEntityMentionName { user_id = 3000, offset = 0, length = 4 }];

        TelegramMessageMapper.ToInfo(mention, Self, NotificationReadMode.Preview)!.MentionsSelf.ShouldBeTrue();
        TelegramMessageMapper.ToInfo(other, Self, NotificationReadMode.Preview)!.MentionsSelf.ShouldBeFalse();
    }

    [Test]
    public void A_mention_by_username_is_not_decided_from_the_text()
    {
        var byEntity = Text("@owner look", fromId: Anna, peerUser: null);
        byEntity.entities = [new MessageEntityMention { offset = 0, length = 6 }];
        byEntity.flags |= Message.Flags.mentioned;
        var byTextOnly = Text("@owner look", fromId: Anna, peerUser: null);

        TelegramMessageMapper.ToInfo(byEntity, Self, NotificationReadMode.Preview)!.MentionsSelf.ShouldBeFalse();
        TelegramMessageMapper.ToInfo(byTextOnly, Self, NotificationReadMode.Preview)!.MentionsSelf.ShouldBeFalse();
    }

    [Test]
    public void A_reply_to_his_message_is_seen_from_the_reply_header()
    {
        var reply = Text("yes", fromId: Anna, peerUser: null);
        reply.reply_to = new MessageReplyHeader { reply_to_msg_id = 3, quote_text = Marker };

        var info = TelegramMessageMapper.ToInfo(reply, Self, NotificationReadMode.Preview)!;

        info.IsReply.ShouldBeTrue();
        info.MentionsSelf.ShouldBeFalse();
        info.Text.ShouldBe("yes");
    }

    [Test]
    public void A_plain_message_in_a_forum_topic_is_no_reply()
    {
        var inTopic = Text("topic chatter", fromId: Anna, peerUser: null);
        inTopic.reply_to = new MessageReplyHeader
        {
            flags = MessageReplyHeader.Flags.forum_topic | MessageReplyHeader.Flags.has_reply_to_msg_id, reply_to_msg_id = TopicTopId,
        };

        TelegramMessageMapper.ToInfo(inTopic, Self, NotificationReadMode.Preview)!.IsReply.ShouldBeFalse();
    }

    [Test]
    public void A_message_in_a_forum_topic_that_replies_to_another_message_is_a_reply()
    {
        var reply = Text("yes", fromId: Anna, peerUser: null);
        reply.reply_to = new MessageReplyHeader
        {
            flags = MessageReplyHeader.Flags.forum_topic | MessageReplyHeader.Flags.has_reply_to_msg_id
                | MessageReplyHeader.Flags.has_reply_to_top_id,
            reply_to_msg_id = 3,
            reply_to_top_id = TopicTopId,
        };

        TelegramMessageMapper.ToInfo(reply, Self, NotificationReadMode.Preview)!.IsReply.ShouldBeTrue();
    }

    [Test]
    public void A_message_in_a_forum_topic_that_mentions_him_by_username_is_neither_a_reply_nor_a_named_mention()
    {
        var mention = Text("@owner look", fromId: Anna, peerUser: null);
        mention.entities = [new MessageEntityMention { offset = 0, length = 6 }];
        mention.flags |= Message.Flags.mentioned;
        mention.reply_to = new MessageReplyHeader
        {
            flags = MessageReplyHeader.Flags.forum_topic | MessageReplyHeader.Flags.has_reply_to_msg_id, reply_to_msg_id = TopicTopId,
        };

        var info = TelegramMessageMapper.ToInfo(mention, Self, NotificationReadMode.Preview)!;

        info.IsReply.ShouldBeFalse();
        info.MentionsSelf.ShouldBeFalse();
    }

    private static IEnumerable<TestCaseData> MediaLabels()
    {
        yield return new TestCaseData(new MessageMediaPhoto(), NotifyPreviewLabels.Photo).SetName("A photo");
        yield return new TestCaseData(new MessageMediaGeo(), NotifyPreviewLabels.Location).SetName("A location");
        yield return new TestCaseData(new MessageMediaGeoLive(), NotifyPreviewLabels.Location).SetName("A live location");
        yield return new TestCaseData(new MessageMediaVenue { title = Marker }, NotifyPreviewLabels.Location).SetName("A venue");
        yield return new TestCaseData(new MessageMediaPoll { poll = new Poll { question = new TextWithEntities { text = Marker } } }, NotifyPreviewLabels.Poll)
            .SetName("A poll");
        yield return new TestCaseData(new MessageMediaDocument { flags = MessageMediaDocument.Flags.voice }, NotifyPreviewLabels.Voice)
            .SetName("A voice note");
        yield return new TestCaseData(Document(new DocumentAttributeAudio { flags = DocumentAttributeAudio.Flags.voice }), NotifyPreviewLabels.Voice)
            .SetName("A voice attribute");
        yield return new TestCaseData(new MessageMediaDocument { flags = MessageMediaDocument.Flags.video }, NotifyPreviewLabels.Video)
            .SetName("A video");
        yield return new TestCaseData(new MessageMediaDocument { flags = MessageMediaDocument.Flags.round }, NotifyPreviewLabels.Video)
            .SetName("A round video");
        yield return new TestCaseData(Document(new DocumentAttributeVideo()), NotifyPreviewLabels.Video).SetName("A video attribute");
        yield return new TestCaseData(Document(new DocumentAttributeSticker(), new DocumentAttributeVideo()), NotifyPreviewLabels.Sticker)
            .SetName("A sticker, also a video sticker");
        yield return new TestCaseData(Document(new DocumentAttributeFilename { file_name = Marker }), NotifyPreviewLabels.File)
            .SetName("A file");
        yield return new TestCaseData(new MessageMediaDocument(), NotifyPreviewLabels.File).SetName("A document without details");
        yield return new TestCaseData(new MessageMediaContact { phone_number = Marker, first_name = Marker }, NotifyPreviewLabels.Other)
            .SetName("A contact");
        yield return new TestCaseData(new MessageMediaDice(), NotifyPreviewLabels.Other).SetName("A dice");
        yield return new TestCaseData(new MessageMediaWebPage(), NotifyPreviewLabels.Other).SetName("A web page without text");
        yield return new TestCaseData(new MessageMediaUnsupported(), NotifyPreviewLabels.Other).SetName("An unsupported media");
    }

    [TestCaseSource(nameof(MediaLabels))]
    public void A_message_without_text_gets_the_label_of_its_media_in_every_mode_and_no_preview(MessageMedia media, string label)
    {
        foreach (var readMode in new[] { NotificationReadMode.Preview, NotificationReadMode.None, NotificationReadMode.Text })
        {
            var info = TelegramMessageMapper.ToInfo(Media(media, string.Empty), Self, readMode)!;

            info.ContentLabel.ShouldBe(label);
            info.Text.ShouldBeEmpty();
        }
    }

    [Test]
    public void A_text_of_format_and_control_characters_only_counts_as_no_text()
    {
        var info = TelegramMessageMapper.ToInfo(Media(new MessageMediaPhoto(), "​‮\u0007 "), Self, NotificationReadMode.Preview)!;

        info.Text.ShouldBeEmpty();
        info.ContentLabel.ShouldBe(NotifyPreviewLabels.Photo);
    }

    [Test]
    public void A_media_message_with_a_caption_gives_the_caption_as_preview_and_no_label()
    {
        var info = TelegramMessageMapper.ToInfo(Media(new MessageMediaPhoto(), "Look at this"), Self, NotificationReadMode.Preview)!;

        info.Text.ShouldBe("Look at this");
        info.ContentLabel.ShouldBeNull();
        TelegramMessageMapper.ToInfo(Media(new MessageMediaPhoto(), "Look at this"), Self, NotificationReadMode.None)!.Text.ShouldBeEmpty();
    }

    [Test]
    public void An_empty_text_message_has_neither_preview_nor_label()
    {
        var info = TelegramMessageMapper.ToInfo(Text(string.Empty, fromId: Anna, peerUser: Anna), Self, NotificationReadMode.Preview)!;

        info.Text.ShouldBeEmpty();
        info.ContentLabel.ShouldBeNull();
    }

    [Test]
    public void An_empty_message_slot_or_a_message_without_a_positive_id_maps_to_nothing()
    {
        var withoutId = Text("x", fromId: Anna, peerUser: Anna);
        withoutId.id = 0;

        TelegramMessageMapper.ToInfo(new MessageEmpty { id = 9 }, Self, NotificationReadMode.Preview).ShouldBeNull();
        TelegramMessageMapper.ToInfo(null, Self, NotificationReadMode.Preview).ShouldBeNull();
        TelegramMessageMapper.ToInfo(withoutId, Self, NotificationReadMode.Preview).ShouldBeNull();
    }

    [Test]
    public void A_forwarded_message_has_the_forwarder_as_sender_and_keeps_nothing_of_the_origin()
    {
        var forwarded = Text("fwd", fromId: Anna, peerUser: Anna);
        forwarded.fwd_from = new MessageFwdHeader { from_name = Marker, from_id = new PeerUser { user_id = 3000 }, post_author = Marker };

        var info = TelegramMessageMapper.ToInfo(forwarded, Self, NotificationReadMode.Preview)!;

        info.SenderUserId.ShouldBe(Anna);
        info.Text.ShouldBe("fwd");
    }

    [Test]
    public void A_channel_post_and_a_message_sent_as_a_channel_have_no_sender()
    {
        var post = Text("news", fromId: null, peerUser: null);
        post.flags |= Message.Flags.post;
        post.post_author = Marker;
        var asChannel = Text("anonymous admin", fromId: null, peerUser: null);
        asChannel.from_id = new PeerChannel { channel_id = Group };

        TelegramMessageMapper.ToInfo(post, Self, NotificationReadMode.Preview)!.SenderUserId.ShouldBeNull();
        TelegramMessageMapper.ToInfo(asChannel, Self, NotificationReadMode.Preview)!.SenderUserId.ShouldBeNull();
    }

    [Test]
    public void A_sender_with_a_zero_or_negative_id_is_no_sender()
    {
        var negative = Text("x", fromId: -1001234567890, peerUser: null);

        TelegramMessageMapper.ToInfo(negative, Self, NotificationReadMode.Preview)!.SenderUserId.ShouldBeNull();
    }

    [Test]
    public void In_text_mode_the_body_is_kept_cleaned_and_capped_with_its_line_breaks()
    {
        var text = "Line one\u200b\u202e\nLine two\u0007\n\n\u05de\u05d9\u05dc\u05d4";

        var info = TelegramMessageMapper.ToInfo(Text(text, fromId: Anna, peerUser: Anna), Self, NotificationReadMode.Text)!;

        info.Text.ShouldBe("Line one\nLine two\n\n\u05de\u05d9\u05dc\u05d4");
        info.ContentLabel.ShouldBeNull();
    }

    [Test]
    public void In_text_mode_a_long_body_is_cut_at_the_cap_and_never_inside_a_surrogate_pair()
    {
        var text = new string('a', TelegramDefaults.MaxBodyChars - 1) + "😀" + new string('b', 100);

        var info = TelegramMessageMapper.ToInfo(Text(text, fromId: Anna, peerUser: Anna), Self, NotificationReadMode.Text)!;

        info.Text.Length.ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxBodyChars);
        char.IsHighSurrogate(info.Text[^1]).ShouldBeFalse();
        info.Text.ShouldStartWith(new string('a', TelegramDefaults.MaxBodyChars - 1));
    }

    [Test]
    public void In_preview_mode_a_long_body_still_gives_the_short_preview_only()
    {
        var text = new string('a', TelegramDefaults.MaxBodyChars);

        var info = TelegramMessageMapper.ToInfo(Text(text, fromId: Anna, peerUser: Anna), Self, NotificationReadMode.Preview)!;

        info.Text.ShouldBe(NotifyPreview.Build(text));
        info.Text.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
    }

    [TestCase(NotificationReadMode.Text)]
    [TestCase(NotificationReadMode.Preview)]
    [TestCase(NotificationReadMode.None)]
    public void A_message_without_text_keeps_its_media_label_in_every_mode(NotificationReadMode readMode)
    {
        var info = TelegramMessageMapper.ToInfo(Media(new MessageMediaPhoto(), "\u200b \n"), Self, readMode)!;

        info.Text.ShouldBeEmpty();
        info.ContentLabel.ShouldBe(NotifyPreviewLabels.Photo);
    }

    [Test]
    public void A_caption_is_kept_in_text_mode_and_the_media_label_is_not_added()
    {
        var info = TelegramMessageMapper.ToInfo(Media(new MessageMediaPhoto(), "Look at this"), Self, NotificationReadMode.Text)!;

        info.Text.ShouldBe("Look at this");
        info.ContentLabel.ShouldBeNull();
    }

    [Test]
    public void A_reply_in_the_same_chat_carries_the_id_of_the_replied_to_message_and_other_replies_do_not()
    {
        var reply = Text("yes", fromId: Anna, peerUser: Anna);
        reply.reply_to = new MessageReplyHeader { reply_to_msg_id = 41 };
        var elsewhere = Text("yes", fromId: Anna, peerUser: Anna);
        elsewhere.reply_to = new MessageReplyHeader { reply_to_msg_id = 41, reply_to_peer_id = new PeerChannel { channel_id = Group } };
        var inTopic = Text("yes", fromId: Anna, peerUser: Anna);
        inTopic.reply_to = new MessageReplyHeader
        {
            flags = MessageReplyHeader.Flags.forum_topic | MessageReplyHeader.Flags.has_reply_to_msg_id, reply_to_msg_id = TopicTopId,
        };
        var plain = Text("yes", fromId: Anna, peerUser: Anna);

        TelegramMessageMapper.ToInfo(reply, Self, NotificationReadMode.Text)!.ReplyToId.ShouldBe(41);
        TelegramMessageMapper.ToInfo(elsewhere, Self, NotificationReadMode.Text)!.ReplyToId.ShouldBeNull();
        TelegramMessageMapper.ToInfo(inTopic, Self, NotificationReadMode.Text)!.ReplyToId.ShouldBeNull();
        TelegramMessageMapper.ToInfo(plain, Self, NotificationReadMode.Text)!.ReplyToId.ShouldBeNull();
    }

    [Test]
    public void Nothing_but_the_text_the_read_mode_allows_is_kept_of_the_text_fields_of_a_message()
    {
        var message = Media(new MessageMediaContact { phone_number = Marker, first_name = Marker, vcard = Marker }, "visible words");
        message.entities = [new MessageEntityTextUrl { url = Marker, offset = 0, length = 7 }];
        message.fwd_from = new MessageFwdHeader { from_name = Marker, post_author = Marker };
        message.post_author = Marker;
        message.reply_to = new MessageReplyHeader { reply_to_msg_id = 3, quote_text = Marker };

        foreach (var readMode in new[] { NotificationReadMode.Preview, NotificationReadMode.None, NotificationReadMode.Text })
        {
            var info = TelegramMessageMapper.ToInfo(message, Self, readMode)!;

            new[] { info.Text, info.ContentLabel ?? string.Empty, info.ToString() }.ShouldAllBe(value => !value.Contains(Marker));
            info.Text.ShouldBe(readMode == NotificationReadMode.None ? string.Empty : "visible words");
        }
    }

    [Test]
    public void A_user_is_named_by_first_and_last_name_cleaned_and_capped()
    {
        var users = TelegramTlMapper.Users(
            new Dictionary<long, User>
            {
                [Anna] = new() { id = Anna, first_name = " Anna‮ ", last_name = "Muster\u0007" },
                [3000] = new() { id = 3000, first_name = new string('n', 500) },
            },
            Self);

        users[Anna].Name.ShouldBe("Anna Muster");
        users[3000].Name.Length.ShouldBe(TelegramDefaults.MaxNameChars);
    }

    [Test]
    public void A_user_without_a_usable_name_is_named_by_username_or_not_at_all_and_never_by_his_id()
    {
        var users = TelegramTlMapper.Users(
            new Dictionary<long, User>
            {
                [Anna] = new() { id = Anna, first_name = "\u0007​‮", username = "anna_m" },
                [3000] = new() { id = 3000, first_name = "\u0001\u0002" },
                [4000] = new() { id = 4000, flags = User.Flags.deleted },
            },
            Self);

        users[Anna].Name.ShouldBe("@anna_m");
        users[3000].Name.ShouldBeEmpty();
        users[4000].Name.ShouldBeEmpty();
        users.Values.ShouldAllBe(user => !user.Name.Contains(user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Test]
    public void A_bot_and_himself_are_marked_and_a_user_with_a_marked_negative_id_is_left_out()
    {
        var users = TelegramTlMapper.Users(
            new Dictionary<long, User>
            {
                [45] = new() { id = 45, first_name = "Ada", flags = User.Flags.bot },
                [Self] = new() { id = Self, first_name = "Owner" },
                [5000] = new() { id = 5000, first_name = "Other self flag", flags = User.Flags.self },
                [-7] = new() { id = -7, first_name = "Broken" },
            },
            Self);

        users[45].IsBot.ShouldBeTrue();
        users[45].IsSelf.ShouldBeFalse();
        users[Self].IsSelf.ShouldBeTrue();
        users[Self].IsBot.ShouldBeFalse();
        users[5000].IsSelf.ShouldBeTrue();
        users.ContainsKey(-7).ShouldBeFalse();
    }

    [Test]
    public void Only_groups_and_supergroups_become_chats_with_cleaned_titles()
    {
        var chats = TelegramTlMapper.Chats(new Dictionary<long, ChatBase>
        {
            [47] = new Chat { id = 47, title = "Family‮" },
            [Group] = new Channel { id = Group, title = "\u0007​", flags = Channel.Flags.megagroup },
            [46] = new Channel { id = 46, title = "News", flags = Channel.Flags.broadcast },
            [48] = new ChatForbidden { id = 48, title = "Gone" },
            [49] = new ChannelForbidden { id = 49, title = "Gone too" },
            [-1001234567890] = new Channel { id = -1001234567890, title = "Marked", flags = Channel.Flags.megagroup },
        });

        chats.Keys.Order(StringComparer.Ordinal).ShouldBe(["g47", "s44"]);
        chats["g47"].Title.ShouldBe("Family");
        chats["g47"].PeerKey.ShouldBe("g47");
        chats["s44"].Title.ShouldBeEmpty();
        chats.Values.ShouldAllBe(chat => !chat.IsBroadcast);
    }

    [Test]
    public void A_peer_takes_its_access_hash_from_the_response_and_a_marked_or_unknown_id_is_no_peer()
    {
        var users = new Dictionary<long, User> { [Anna] = new() { id = Anna, access_hash = 77 } };
        var chats = new Dictionary<long, ChatBase>
        {
            [Group] = new Channel { id = Group, access_hash = 9, flags = Channel.Flags.megagroup },
            [46] = new Channel { id = 46, access_hash = 8, flags = Channel.Flags.broadcast },
            [49] = new ChannelForbidden { id = 49, access_hash = 7 },
        };

        TelegramTlMapper.PeerOf(new PeerUser { user_id = Anna }, users, chats).ShouldBe(new TelegramPeer(TelegramPeerKind.User, Anna, 77));
        TelegramTlMapper.PeerOf(new PeerChat { chat_id = 47 }, users, chats).ShouldBe(new TelegramPeer(TelegramPeerKind.BasicGroup, 47, 0));
        TelegramTlMapper.PeerOf(new PeerChannel { channel_id = Group }, users, chats)
            .ShouldBe(new TelegramPeer(TelegramPeerKind.Supergroup, Group, 9));
        TelegramTlMapper.PeerOf(new PeerChannel { channel_id = 46 }, users, chats)!.Kind.ShouldBe(TelegramPeerKind.Channel);
        TelegramTlMapper.PeerOf(new PeerChannel { channel_id = 49 }, users, chats).ShouldBeNull();
        TelegramTlMapper.PeerOf(new PeerUser { user_id = 3000 }, users, chats).ShouldBeNull();
        TelegramTlMapper.PeerOf(new PeerChannel { channel_id = -1001234567890 }, users, chats).ShouldBeNull();
        TelegramTlMapper.PeerOf(new PeerChat { chat_id = -47 }, users, chats).ShouldBeNull();
    }

    [TestCase((Channel.Flags)0)]
    [TestCase(Channel.Flags.broadcast)]
    [TestCase(Channel.Flags.megagroup)]
    [TestCase(Channel.Flags.gigagroup)]
    [TestCase(Channel.Flags.megagroup | Channel.Flags.gigagroup)]
    [TestCase(Channel.Flags.broadcast | Channel.Flags.gigagroup)]
    public void A_channel_is_a_supergroup_exactly_when_the_library_calls_it_a_group(Channel.Flags flags)
    {
        var channel = new Channel { id = Group, access_hash = 9, title = "T", flags = flags };
        var chats = new Dictionary<long, ChatBase> { [Group] = channel };

        var kind = TelegramTlMapper.PeerOf(new PeerChannel { channel_id = Group }, null, chats)!.Kind;

        (kind == TelegramPeerKind.Supergroup).ShouldBe(channel.IsGroup);
        TelegramTlMapper.Chats(chats).ContainsKey("s44").ShouldBe(channel.IsGroup);
    }

    [Test]
    public void A_peer_becomes_the_input_peer_of_its_kind()
    {
        TelegramTlMapper.InputOf(new TelegramPeer(TelegramPeerKind.User, Anna, 77)).ShouldBeOfType<InputPeerUser>().access_hash.ShouldBe(77);
        TelegramTlMapper.InputOf(new TelegramPeer(TelegramPeerKind.BasicGroup, 47, 0)).ShouldBeOfType<InputPeerChat>().chat_id.ShouldBe(47);
        TelegramTlMapper.InputOf(new TelegramPeer(TelegramPeerKind.Supergroup, Group, 9)).ShouldBeOfType<InputPeerChannel>().channel_id
            .ShouldBe(Group);
    }

    private static Message Text(string text, long? fromId, long? peerUser) => new()
    {
        id = 7,
        date = Sent,
        message = text,
        from_id = fromId is { } from ? new PeerUser { user_id = from } : null,
        peer_id = peerUser is { } peer ? new PeerUser { user_id = peer } : new PeerChannel { channel_id = Group },
    };

    private static Message Media(MessageMedia media, string caption)
    {
        var message = Text(caption, fromId: Anna, peerUser: Anna);
        message.media = media;
        return message;
    }

    private static MessageMediaDocument Document(params DocumentAttribute[] attributes) =>
        new() { document = new Document { attributes = attributes } };
}
