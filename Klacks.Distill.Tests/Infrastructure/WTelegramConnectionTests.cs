// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Shouldly;
using TL;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The real wrapper over the real read-only client, answered by a script instead of Telegram: the documented call forms with every
/// count and id given explicitly, the mapping to Distill's types, the error boundary (no library or Telegram text escapes), the
/// session bytes, the cancellation, disposing, and the explicit sign-in path.
/// </summary>
[TestFixture]
public class WTelegramConnectionTests
{
    private const long Self = 1000;
    private const long Anna = 2000;
    private const long AnnaHash = 77;
    private const string Marker = "library-text-marker-3a7f";
    private const string PhoneNumber = "+41790000042";
    private static readonly DateTime Sent = new(2026, 11, 27, 9, 30, 0, DateTimeKind.Utc);
    private static readonly TelegramPeer AnnaPeer = new(TelegramPeerKind.User, Anna, AnnaHash);
    private static readonly TelegramPeer Supergroup = new(TelegramPeerKind.Supergroup, 44, 9);

    private readonly LogCapture _logs = new();

    [SetUp]
    public void ClearLogs() => _logs.Clear();

    [Test]
    public async Task The_history_after_a_cursor_uses_the_newer_than_form_and_comes_back_oldest_first()
    {
        var script = Script().Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages
        {
            messages = [Text(12), Text(11), Text(10), Text(9)],
            users = new Dictionary<long, User> { [Anna] = new() { id = Anna, first_name = "Anna", access_hash = AnnaHash } },
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetHistoryAfterAsync(AnnaPeer, 10, CancellationToken.None);

        var sent = script.Sent.OfType<TL.Methods.Messages_GetHistory>().Single();
        sent.peer.ShouldBeOfType<InputPeerUser>().access_hash.ShouldBe(AnnaHash);
        sent.offset_id.ShouldBe(11);
        sent.add_offset.ShouldBe(-50);
        sent.limit.ShouldBe(50);
        sent.min_id.ShouldBe(10);
        sent.max_id.ShouldBe(0);
        page.Messages.Select(message => message.Id).ShouldBe([11, 12]);
        page.Users[Anna].Name.ShouldBe("Anna");
    }

    [Test]
    public async Task The_history_up_to_a_message_asks_for_the_message_and_the_older_ones_and_comes_back_newest_first()
    {
        var script = Script().Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages
        {
            messages = [Text(9), Text(11), Text(10), Text(12)],
            users = new Dictionary<long, User> { [Anna] = new() { id = Anna, first_name = "Anna", access_hash = AnnaHash } },
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetHistoryUpToAsync(AnnaPeer, 11, 6, CancellationToken.None);

        var sent = script.Sent.OfType<TL.Methods.Messages_GetHistory>().Single();
        sent.peer.ShouldBeOfType<InputPeerUser>().access_hash.ShouldBe(AnnaHash);
        sent.offset_id.ShouldBe(12);
        sent.add_offset.ShouldBe(0);
        sent.limit.ShouldBe(6);
        sent.min_id.ShouldBe(0);
        sent.max_id.ShouldBe(0);
        page.Messages.Select(message => message.Id).ShouldBe([11, 10, 9]);
    }

    [Test]
    public async Task The_history_of_a_supergroup_reads_the_channel_answer()
    {
        var script = Script().Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_ChannelMessages
        {
            messages = [Text(5)],
            users = new Dictionary<long, User> { [Anna] = new() { id = Anna, first_name = "Anna" } },
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetHistoryAfterAsync(Supergroup, 0, CancellationToken.None);

        script.Sent.OfType<TL.Methods.Messages_GetHistory>().Single().peer.ShouldBeOfType<InputPeerChannel>().access_hash.ShouldBe(9);
        page.Messages.Single().Id.ShouldBe(5);
        page.Users.ContainsKey(Anna).ShouldBeTrue();
    }

    [Test]
    public async Task The_history_before_a_date_asks_for_the_newest_messages_sent_before_it_and_comes_back_newest_first()
    {
        const int limit = 37;
        var boundary = new DateTime(2026, 11, 27, 7, 58, 0, DateTimeKind.Utc);
        var script = Script().Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages
        {
            messages = [Text(5), new MessageEmpty { id = 9 }, Text(7)], users = [], chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetHistoryBeforeAsync(AnnaPeer, boundary, limit, CancellationToken.None);

        var sent = script.Sent.OfType<TL.Methods.Messages_GetHistory>().Single();
        sent.offset_date.ShouldBe(boundary);
        sent.limit.ShouldBe(limit);
        sent.add_offset.ShouldBe(0);
        sent.offset_id.ShouldBe(0);
        sent.min_id.ShouldBe(0);
        sent.max_id.ShouldBe(0);
        page.Messages.Select(message => message.Id).ShouldBe([7, 5]);
        page.HighestReturnedId.ShouldBe(9);
    }

    [Test]
    public async Task The_history_before_a_date_of_a_chat_without_older_messages_is_empty()
    {
        var script = Script().Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages { messages = [], users = [], chats = [] });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetHistoryBeforeAsync(AnnaPeer, Sent, TelegramDefaults.ProbeLimit, CancellationToken.None);

        page.Messages.ShouldBeEmpty();
        page.ReturnedCount.ShouldBe(0);
        page.HighestReturnedId.ShouldBe(0);
    }

    [Test]
    public async Task The_mention_search_uses_the_mentions_filter_an_empty_query_and_keeps_its_bounds()
    {
        var script = Script().Answer<TL.Methods.Messages_Search>(_ => new Messages_ChannelMessages
        {
            messages = [Text(31), Text(95), Text(60), Text(30)], users = [], chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.SearchMentionsAsync(Supergroup, 30, 90, Sent, CancellationToken.None);

        var sent = script.Sent.OfType<TL.Methods.Messages_Search>().Single();
        sent.q.ShouldBe(string.Empty);
        sent.filter.ShouldBeOfType<InputMessagesFilterMyMentions>();
        sent.min_id.ShouldBe(30);
        sent.offset_id.ShouldBe(90);
        sent.min_date.ShouldBe(Sent);
        sent.limit.ShouldBe(50);
        sent.peer.ShouldBeOfType<InputPeerChannel>();
        page.Messages.Select(message => message.Id).ShouldBe([60, 31]);
    }

    [Test]
    public async Task A_history_page_carries_what_telegram_returned_before_mapping_and_filtering()
    {
        var script = Script().Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages
        {
            messages = [new MessageEmpty { id = 14 }, Text(13), Text(12), Text(10)], users = [], chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetHistoryAfterAsync(AnnaPeer, 10, CancellationToken.None);

        page.Messages.Select(message => message.Id).ShouldBe([12, 13]);
        page.ReturnedCount.ShouldBe(4);
        page.LowestReturnedId.ShouldBe(10);
        page.HighestReturnedId.ShouldBe(14);
    }

    [Test]
    public async Task A_message_page_carries_the_total_count_telegram_gives_for_the_whole_list()
    {
        const int sliceCount = 2500;
        const int channelCount = 730;
        var answers = new Queue<Messages_MessagesBase>(
        [
            new Messages_MessagesSlice { count = sliceCount, messages = [Text(9), Text(8)], users = [], chats = [] },
            new Messages_ChannelMessages { count = channelCount, messages = [Text(9)], users = [], chats = [] },
            new Messages_Messages { messages = [Text(9), Text(8), Text(7)], users = [], chats = [] },
        ]);
        var script = Script().Answer<TL.Methods.Messages_Search>(_ => answers.Dequeue());
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        (await connection.SearchMentionsAsync(Supergroup, 0, 0, null, CancellationToken.None)).TotalCount.ShouldBe(sliceCount);
        (await connection.SearchMentionsAsync(Supergroup, 0, 0, null, CancellationToken.None)).TotalCount.ShouldBe(channelCount);
        (await connection.SearchMentionsAsync(Supergroup, 0, 0, null, CancellationToken.None)).TotalCount.ShouldBe(3);
    }

    [Test]
    public async Task A_full_search_page_filtered_to_nothing_still_says_that_it_was_full()
    {
        var script = Script().Answer<TL.Methods.Messages_Search>(_ => new Messages_ChannelMessages
        {
            messages = Enumerable.Range(90, 50).Select(id => (MessageBase)Text(id)).ToArray(), users = [], chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.SearchMentionsAsync(Supergroup, 30, 90, null, CancellationToken.None);

        page.Messages.ShouldBeEmpty();
        page.ReturnedCount.ShouldBe(50);
        page.LowestReturnedId.ShouldBe(90);
        page.HighestReturnedId.ShouldBe(139);
    }

    [Test]
    public async Task The_chat_list_is_the_main_folder_without_pinned_chats_and_a_full_slice_has_a_next_page()
    {
        var dialogs = Enumerable.Range(1, 100).Select(id => new Dialog { peer = new PeerUser { user_id = id }, top_message = id }).ToArray();
        var script = Script().Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_DialogsSlice
        {
            count = 300,
            dialogs = dialogs,
            messages = dialogs.Select(dialog => (MessageBase)new Message { id = dialog.top_message, date = Sent, peer_id = dialog.peer }).ToArray(),
            users = dialogs.ToDictionary(dialog => ((PeerUser)dialog.peer).user_id, dialog => new User { id = ((PeerUser)dialog.peer).user_id, access_hash = 1 }),
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetDialogsAsync(null, CancellationToken.None);

        var sent = script.Sent.OfType<TL.Methods.Messages_GetDialogs>().Single();
        sent.folder_id.ShouldBe(0);
        sent.flags.HasFlag(TL.Methods.Messages_GetDialogs.Flags.exclude_pinned).ShouldBeTrue();
        sent.flags.HasFlag(TL.Methods.Messages_GetDialogs.Flags.has_folder_id).ShouldBeTrue();
        sent.limit.ShouldBe(100);
        sent.offset_peer.ShouldBeNull();
        page.Dialogs.Count.ShouldBe(100);
        page.Dialogs[0].TopMessageUtc.ShouldBe(Sent);
        page.Next.ShouldNotBeNull();
        page.Next.Peer.Id.ShouldBe(100);
        page.Next.MessageId.ShouldBe(100);
        page.Next.DateUtc.ShouldBe(Sent);
        page.ReachedEnd.ShouldBeFalse();
    }

    [Test]
    public async Task A_chat_of_the_list_carries_its_read_inbox_max_id_and_whether_its_top_message_is_the_owners_own()
    {
        Dialog[] dialogs =
        [
            new Dialog { peer = new PeerUser { user_id = 2 }, top_message = 7, read_inbox_max_id = 5 },
            new Dialog { peer = new PeerUser { user_id = 3 }, top_message = 9, read_inbox_max_id = 9 },
        ];
        var script = Script().Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_Dialogs
        {
            dialogs = dialogs,
            messages =
            [
                new Message { id = 7, date = Sent, peer_id = dialogs[0].peer, flags = Message.Flags.out_ },
                new Message { id = 9, date = Sent, peer_id = dialogs[1].peer },
            ],
            users = new Dictionary<long, User> { [2] = new User { id = 2, access_hash = 1 }, [3] = new User { id = 3, access_hash = 1 } },
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetDialogsAsync(null, CancellationToken.None);

        page.Dialogs.Select(dialog => (dialog.ReadInboxMaxId, dialog.TopMessageOutgoing)).ShouldBe([(5, true), (9, false)]);
    }

    [Test]
    public async Task A_full_slice_whose_last_chats_cannot_be_addressed_continues_after_the_last_chat_that_can()
    {
        var dialogs = Enumerable.Range(1, 100).Select(id => new Dialog { peer = new PeerUser { user_id = id }, top_message = id }).ToArray();
        var script = Script().Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_DialogsSlice
        {
            count = 300,
            dialogs = dialogs,
            messages = dialogs.Select(dialog => (MessageBase)new Message { id = dialog.top_message, date = Sent, peer_id = dialog.peer }).ToArray(),
            users = new Dictionary<long, User> { [1] = new() { id = 1, access_hash = 1 } },
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetDialogsAsync(null, CancellationToken.None);

        page.Dialogs.Count.ShouldBe(1);
        page.Next.ShouldNotBeNull();
        page.Next.Peer.Id.ShouldBe(1);
        page.ReachedEnd.ShouldBeFalse();
    }

    [Test]
    public async Task A_full_slice_of_which_no_chat_can_be_addressed_has_no_next_page_but_has_not_reached_the_end()
    {
        var dialogs = Enumerable.Range(1, 100).Select(id => new Dialog { peer = new PeerUser { user_id = id }, top_message = id }).ToArray();
        var script = Script().Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_DialogsSlice
        {
            count = 300,
            dialogs = dialogs,
            messages = dialogs.Select(dialog => (MessageBase)new Message { id = dialog.top_message, date = Sent, peer_id = dialog.peer }).ToArray(),
            users = [],
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetDialogsAsync(null, CancellationToken.None);

        page.Dialogs.ShouldBeEmpty();
        page.Next.ShouldBeNull();
        page.ReachedEnd.ShouldBeFalse();
    }

    [Test]
    public async Task A_full_slice_whose_last_chats_have_no_date_continues_after_the_last_dated_chat()
    {
        const int lastDated = 97;
        var dialogs = Enumerable.Range(1, 100).Select(id => new Dialog { peer = new PeerUser { user_id = id }, top_message = id }).ToArray();
        var script = Script().Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_DialogsSlice
        {
            count = 300,
            dialogs = dialogs,
            messages = dialogs.Take(lastDated)
                .Select(dialog => (MessageBase)new Message { id = dialog.top_message, date = Sent, peer_id = dialog.peer })
                .ToArray(),
            users = dialogs.ToDictionary(dialog => ((PeerUser)dialog.peer).user_id, dialog => new User { id = ((PeerUser)dialog.peer).user_id, access_hash = 1 }),
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetDialogsAsync(null, CancellationToken.None);

        page.Dialogs.Count.ShouldBe(100);
        page.Next.ShouldNotBeNull();
        page.Next.Peer.Id.ShouldBe(lastDated);
        page.Next.MessageId.ShouldBe(lastDated);
        page.Next.DateUtc.ShouldBe(Sent);
        page.ReachedEnd.ShouldBeFalse();
    }

    [Test]
    public async Task A_full_slice_without_any_dated_chat_has_no_next_page_but_has_not_reached_the_end()
    {
        var dialogs = Enumerable.Range(1, 100).Select(id => new Dialog { peer = new PeerUser { user_id = id }, top_message = id }).ToArray();
        var script = Script().Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_DialogsSlice
        {
            count = 300,
            dialogs = dialogs,
            messages = [],
            users = dialogs.ToDictionary(dialog => ((PeerUser)dialog.peer).user_id, dialog => new User { id = ((PeerUser)dialog.peer).user_id, access_hash = 1 }),
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetDialogsAsync(null, CancellationToken.None);

        page.Dialogs.Count.ShouldBe(100);
        page.Next.ShouldBeNull();
        page.ReachedEnd.ShouldBeFalse();
    }

    [Test]
    public async Task A_full_slice_of_channels_only_has_a_next_page()
    {
        var dialogs = Enumerable.Range(1, 100).Select(id => new Dialog { peer = new PeerChannel { channel_id = id }, top_message = id }).ToArray();
        var script = Script().Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_DialogsSlice
        {
            count = 300,
            dialogs = dialogs,
            messages = dialogs.Select(dialog => (MessageBase)new Message { id = dialog.top_message, date = Sent, peer_id = dialog.peer }).ToArray(),
            users = [],
            chats = dialogs.ToDictionary(
                dialog => ((PeerChannel)dialog.peer).channel_id,
                dialog => (ChatBase)new Channel { id = ((PeerChannel)dialog.peer).channel_id, access_hash = 3, flags = Channel.Flags.broadcast }),
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetDialogsAsync(null, CancellationToken.None);

        page.Dialogs.ShouldAllBe(dialog => dialog.Peer.Kind == TelegramPeerKind.Channel);
        page.Next.ShouldNotBeNull();
        page.Next.Peer.Id.ShouldBe(100);
        page.ReachedEnd.ShouldBeFalse();
    }

    [Test]
    public async Task The_next_chat_list_page_starts_at_the_offset_and_the_last_page_has_no_next()
    {
        var script = Script().Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_Dialogs
        {
            dialogs =
            [
                new Dialog { peer = new PeerChannel { channel_id = 46 }, top_message = 3, folder_id = 1, unread_mentions_count = 2 },
                new Dialog { peer = new PeerChannel { channel_id = 44 }, top_message = 7 },
                new DialogFolder(),
                new Dialog { peer = new PeerUser { user_id = 3000 }, top_message = 4 },
            ],
            messages =
            [
                new Message { id = 3, date = Sent, peer_id = new PeerChannel { channel_id = 46 } },
                new Message { id = 7, date = Sent.AddHours(1), peer_id = new PeerChannel { channel_id = 44 } },
                new Message { id = 7, date = Sent.AddHours(2), peer_id = new PeerUser { user_id = 44 } },
            ],
            users = [],
            chats = new Dictionary<long, ChatBase>
            {
                [46] = new Channel { id = 46, access_hash = 8, flags = Channel.Flags.broadcast },
                [44] = new Channel { id = 44, access_hash = 9, title = "Team", flags = Channel.Flags.megagroup },
            },
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetDialogsAsync(new TelegramDialogOffset(Sent, 12, AnnaPeer), CancellationToken.None);

        var sent = script.Sent.OfType<TL.Methods.Messages_GetDialogs>().Single();
        sent.offset_date.ShouldBe(Sent);
        sent.offset_id.ShouldBe(12);
        sent.offset_peer.ShouldBeOfType<InputPeerUser>().user_id.ShouldBe(Anna);
        page.Dialogs.Select(dialog => dialog.Peer.Kind).ShouldBe([TelegramPeerKind.Channel, TelegramPeerKind.Supergroup]);
        page.Dialogs[0].FolderId.ShouldBe(1);
        page.Dialogs[0].UnreadMentionsCount.ShouldBe(2);
        page.Dialogs[1].TopMessageUtc.ShouldBe(Sent.AddHours(1));
        page.Dialogs.ShouldAllBe(dialog => !dialog.IsPinned);
        page.Chats.Keys.ShouldBe(["s44"]);
        page.Chats["s44"].Title.ShouldBe("Team");
        page.Next.ShouldBeNull();
        page.ReachedEnd.ShouldBeTrue();
    }

    [Test]
    public async Task The_pinned_chats_are_the_pinned_chats_of_the_main_folder()
    {
        var script = Script().Answer<TL.Methods.Messages_GetPinnedDialogs>(_ => new Messages_PeerDialogs
        {
            dialogs = [new Dialog { peer = new PeerUser { user_id = Anna }, top_message = 9 }],
            messages = [new Message { id = 9, date = Sent, peer_id = new PeerUser { user_id = Anna } }],
            users = new Dictionary<long, User> { [Anna] = new() { id = Anna, access_hash = AnnaHash, first_name = "Anna" } },
            chats = [],
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var page = await connection.GetPinnedDialogsAsync(CancellationToken.None);

        script.Sent.OfType<TL.Methods.Messages_GetPinnedDialogs>().Single().folder_id.ShouldBe(0);
        page.Dialogs.Single().IsPinned.ShouldBeTrue();
        page.Dialogs.Single().Peer.ShouldBe(AnnaPeer);
        page.Next.ShouldBeNull();
        page.ReachedEnd.ShouldBeTrue();
    }

    [Test]
    public async Task Every_read_call_gives_every_count_offset_and_id_explicitly()
    {
        var script = Script()
            .Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages { messages = [], users = [], chats = [] })
            .Answer<TL.Methods.Messages_Search>(_ => new Messages_Messages { messages = [], users = [], chats = [] })
            .Answer<TL.Methods.Messages_GetDialogs>(_ => new Messages_Dialogs { dialogs = [], messages = [], users = [], chats = [] })
            .Answer<TL.Methods.Messages_GetPinnedDialogs>(_ => new Messages_PeerDialogs { dialogs = [], messages = [], users = [], chats = [] })
            .Answer<TL.Methods.Users_GetUsers>(_ => new UserBase[] { new User { id = Self, first_name = "Owner" } });
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        await connection.GetHistoryAfterAsync(AnnaPeer, 1, CancellationToken.None);
        await connection.GetHistoryBeforeAsync(AnnaPeer, Sent, TelegramDefaults.HistoryPageSize, CancellationToken.None);
        await connection.SearchMentionsAsync(Supergroup, 0, 0, null, CancellationToken.None);
        await connection.GetDialogsAsync(null, CancellationToken.None);
        await connection.GetPinnedDialogsAsync(CancellationToken.None);
        await connection.GetSelfAsync(CancellationToken.None);

        script.Sent.Count.ShouldBe(6);
        script.Sent.SelectMany(TelegramScript.LibraryDefaultFields).ShouldBeEmpty();
        script.Sent.OfType<TL.Methods.Users_GetUsers>().Single().id.Single().ShouldBeOfType<InputUserSelf>();
    }

    [Test]
    public async Task The_script_refuses_a_request_that_keeps_a_library_default()
    {
        var script = Script().Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages { messages = [], users = [], chats = [] });
        using var client = new ScriptedTelegramClient(script, TelegramConnectionPurpose.Pass);

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => client.Messages_GetHistory(InputPeer.Self, offset_id: 1));

        exception.Message.ShouldContain("limit");
    }

    [Test]
    public async Task The_own_user_is_his_id_his_cleaned_first_name_and_two_digits_of_his_phone()
    {
        var script = Script().Answer<TL.Methods.Users_GetUsers>(_ => new UserBase[]
        {
            new User { id = Self, first_name = "Heri‮\u0007", last_name = "Secret-surname", phone = "41790000042" },
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.Test);

        var self = await connection.GetSelfAsync(CancellationToken.None);

        self.UserId.ShouldBe(Self);
        self.FirstName.ShouldBe("Heri");
        self.PhoneLastDigits.ShouldBe("42");
        self.ToString().ShouldNotContain("41790000042");
    }

    [Test]
    public async Task An_answer_without_the_own_user_means_a_new_sign_in_is_needed()
    {
        var script = Script().Answer<TL.Methods.Users_GetUsers>(_ => new UserBase[] { new UserEmpty { id = Self } });
        await using var connection = Connection(script, TelegramConnectionPurpose.Test);

        (await Should.ThrowAsync<TelegramCallException>(() => connection.GetSelfAsync(CancellationToken.None)))
            .Kind.ShouldBe(TelegramErrorKind.SignInRequired);
    }

    [Test]
    public async Task Connecting_goes_through_the_read_only_connect_only()
    {
        var script = Script();
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        await connection.ConnectAsync(CancellationToken.None);

        script.Connects.ShouldBe(1);
        script.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task A_flood_wait_becomes_distills_own_error_with_the_wait()
    {
        var script = Script().Fail<TL.Methods.Messages_GetHistory>(new RpcException(420, "FLOOD_WAIT_X", 30));
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var exception = await Should.ThrowAsync<TelegramCallException>(() => connection.GetHistoryAfterAsync(AnnaPeer, 1, CancellationToken.None));

        exception.Kind.ShouldBe(TelegramErrorKind.FloodWait);
        exception.RetryAfterSeconds.ShouldBe(30);
    }

    [Test]
    public async Task A_group_he_left_is_a_gone_peer()
    {
        var script = Script().Fail<TL.Methods.Messages_Search>(new RpcException(406, "CHANNEL_PRIVATE", -1));
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        (await Should.ThrowAsync<TelegramCallException>(() => connection.SearchMentionsAsync(Supergroup, 0, 0, null, CancellationToken.None)))
            .Kind.ShouldBe(TelegramErrorKind.PeerGone);
    }

    [Test]
    public async Task A_refused_request_becomes_method_refused_with_one_error_line_naming_the_request_type()
    {
        await using var connection = Connection(Script(), TelegramConnectionPurpose.Test);

        var exception = await Should.ThrowAsync<TelegramCallException>(() => connection.GetDialogsAsync(null, CancellationToken.None));

        exception.Kind.ShouldBe(TelegramErrorKind.MethodRefused);
        _logs.ErrorCount.ShouldBe(1);
        _logs.Messages.Single().ShouldContain("Messages_GetDialogs");
    }

    [Test]
    public async Task An_rpc_error_text_never_leaves_the_wrapper()
    {
        var script = Script().Fail<TL.Methods.Messages_GetHistory>(new RpcException(400, Marker, -1));
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var exception = await Should.ThrowAsync<TelegramCallException>(() => connection.GetHistoryAfterAsync(AnnaPeer, 1, CancellationToken.None));

        exception.Kind.ShouldBe(TelegramErrorKind.Other);
        exception.InnerException.ShouldBeNull();
        exception.ToString().ShouldNotContain(Marker);
        _logs.AllText.ShouldAllBe(text => !text.Contains(Marker));
    }

    private static IEnumerable<TestCaseData> LibraryFailures()
    {
        yield return new TestCaseData(new WTelegram.WTException(Marker), TelegramErrorKind.Unreachable).SetName("A library failure");
        yield return new TestCaseData(new IOException(Marker), TelegramErrorKind.Unreachable).SetName("A broken connection");
        yield return new TestCaseData(new TimeoutException(Marker), TelegramErrorKind.Unreachable).SetName("A timeout");
        yield return new TestCaseData(new OperationCanceledException(Marker), TelegramErrorKind.Unreachable)
            .SetName("A cancellation that is not the caller's");
        yield return new TestCaseData(new InvalidOperationException(Marker), TelegramErrorKind.Other).SetName("An unexpected failure");
        yield return new TestCaseData(new NullReferenceException(Marker), TelegramErrorKind.Other).SetName("A null reference");
    }

    [TestCaseSource(nameof(LibraryFailures))]
    public async Task A_library_failure_leaves_as_its_kind_without_its_text(Exception failure, TelegramErrorKind kind)
    {
        var script = Script().Fail<TL.Methods.Messages_GetHistory>(failure);
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        var exception = await Should.ThrowAsync<TelegramCallException>(() => connection.GetHistoryAfterAsync(AnnaPeer, 1, CancellationToken.None));

        exception.Kind.ShouldBe(kind);
        exception.InnerException.ShouldBeNull();
        exception.ToString().ShouldNotContain(Marker);
        _logs.AllText.ShouldAllBe(text => !text.Contains(Marker));
        _logs.Entries.ShouldAllBe(entry => entry.ExceptionText == null);
    }

    [Test]
    public async Task A_cancelled_token_abandons_a_call_that_does_not_answer()
    {
        var script = Script(new TaskCompletionSource()).Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages());
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var exception = await Should.ThrowAsync<OperationCanceledException>(() => connection.GetHistoryAfterAsync(AnnaPeer, 1, cancel.Token));

        exception.CancellationToken.ShouldBe(cancel.Token);
    }

    [Test]
    public async Task An_abandoned_call_that_fails_later_leaves_no_unobserved_task_exception()
    {
        var unobserved = new ConcurrentBag<string>();
        EventHandler<UnobservedTaskExceptionEventArgs> watch = (_, args) =>
        {
            if (args.Exception.ToString().Contains(Marker, StringComparison.Ordinal))
            {
                unobserved.Add(Marker);
            }
        };
        TaskScheduler.UnobservedTaskException += watch;
        try
        {
            var hold = new TaskCompletionSource();
            await AbandonAsync(hold);
            hold.SetException(new InvalidOperationException(Marker));
            await Task.Yield();
            for (var round = 0; round < 3; round++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            unobserved.ShouldBeEmpty();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= watch;
        }
    }

    [Test]
    public async Task A_password_needed_answer_of_the_sign_in_is_the_password_step()
    {
        var script = Script().Fail<TL.Methods.Auth_SignIn>(new RpcException(401, "SESSION_PASSWORD_NEEDED", -1));
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        (await connection.SignInAsync(PhoneNumber, "hash", "12345", CancellationToken.None)).ShouldBe(TelegramAuthorizationStep.PasswordRequired);
    }

    [Test]
    public async Task A_wrong_code_is_code_invalid()
    {
        var script = Script().Fail<TL.Methods.Auth_SignIn>(new RpcException(400, "PHONE_CODE_INVALID", -1));
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        (await Should.ThrowAsync<TelegramCallException>(() => connection.SignInAsync(PhoneNumber, "hash", "12345", CancellationToken.None)))
            .Kind.ShouldBe(TelegramErrorKind.CodeInvalid);
    }

    [Test]
    public async Task A_number_without_an_account_is_never_registered()
    {
        var script = Script().Answer<TL.Methods.Auth_SignIn>(_ => new Auth_AuthorizationSignUpRequired());
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        (await connection.SignInAsync(PhoneNumber, "hash", "12345", CancellationToken.None)).ShouldBe(TelegramAuthorizationStep.SignUpRequired);
        script.Sent.Select(request => request.GetType().Name).ShouldBe(["Auth_SignIn"]);
    }

    [Test]
    public async Task A_correct_code_signs_the_connection_in_and_the_library_saves_the_session()
    {
        var script = Script().Answer<TL.Methods.Auth_SignIn>(_ => new Auth_Authorization { user = new User { id = Self, first_name = "Owner" } });
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        var step = await connection.SignInAsync(PhoneNumber, "hash-1", "12345", CancellationToken.None);

        step.ShouldBe(TelegramAuthorizationStep.Authorized);
        var sent = script.Sent.OfType<TL.Methods.Auth_SignIn>().Single();
        sent.phone_number.ShouldBe(PhoneNumber);
        sent.phone_code_hash.ShouldBe("hash-1");
        sent.phone_code.ShouldBe("12345");
        connection.LatestSession.ShouldNotBeNull();
        connection.LatestSession.ShouldNotBeEmpty();
    }

    [Test]
    public async Task An_authorization_without_a_user_is_a_failed_sign_in()
    {
        var script = Script().Answer<TL.Methods.Auth_SignIn>(_ => new Auth_Authorization());
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        (await Should.ThrowAsync<TelegramCallException>(() => connection.SignInAsync(PhoneNumber, "hash", "12345", CancellationToken.None)))
            .Kind.ShouldBe(TelegramErrorKind.SignInFailed);
    }

    private static IEnumerable<TestCaseData> Deliveries()
    {
        yield return new TestCaseData(new Auth_SentCodeTypeApp(), TelegramCodeDelivery.App, false).SetName("In the Telegram app");
        yield return new TestCaseData(new Auth_SentCodeTypeSms(), TelegramCodeDelivery.Sms, false).SetName("By SMS");
        yield return new TestCaseData(new Auth_SentCodeTypeCall(), TelegramCodeDelivery.Other, false).SetName("By a call");
        yield return new TestCaseData(new Auth_SentCodeTypeSetUpEmailRequired(), TelegramCodeDelivery.Other, true)
            .SetName("Only after a login e-mail is set up");
    }

    [TestCaseSource(nameof(Deliveries))]
    public async Task A_code_request_sends_the_own_credentials_and_reports_how_the_code_was_delivered(
        Auth_SentCodeType type, TelegramCodeDelivery delivery, bool emailSetupRequired)
    {
        var script = Script().Answer<TL.Methods.Auth_SendCode>(_ => new Auth_SentCode { phone_code_hash = "hash-1", type = type });
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        var sent = await connection.SendCodeAsync(PhoneNumber, CancellationToken.None);

        var request = script.Sent.OfType<TL.Methods.Auth_SendCode>().Single();
        request.phone_number.ShouldBe(PhoneNumber);
        request.api_id.ShouldBe(ScriptedTelegramClient.TestApiId);
        request.api_hash.ShouldBe(ScriptedTelegramClient.TestApiHash);
        sent.PhoneCodeHash.ShouldBe("hash-1");
        sent.Delivery.ShouldBe(delivery);
        sent.EmailSetupRequired.ShouldBe(emailSetupRequired);
        sent.AlreadyAuthorized.ShouldBeFalse();
    }

    [Test]
    public async Task A_sent_code_names_telegrams_way_of_this_code_and_of_the_next_one()
    {
        var script = Script().Answer<TL.Methods.Auth_SendCode>(_ => new Auth_SentCode
        {
            phone_code_hash = "hash-1",
            type = new Auth_SentCodeTypeApp(),
            flags = Auth_SentCode.Flags.has_next_type,
            next_type = Auth_CodeType.Sms,
        });
        var bare = Script().Answer<TL.Methods.Auth_ResendCode>(_ => new Auth_SentCode { phone_code_hash = "hash-2", type = new Auth_SentCodeTypeSms() });
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);
        await using var resending = Connection(bare, TelegramConnectionPurpose.SignIn);

        var sent = await connection.SendCodeAsync(PhoneNumber, CancellationToken.None);
        var resent = await resending.ResendCodeAsync(PhoneNumber, "hash-1", CancellationToken.None);

        (sent.CodeType, sent.NextCodeType).ShouldBe((nameof(Auth_SentCodeTypeApp), nameof(Auth_CodeType.Sms)));
        (resent.CodeType, resent.NextCodeType).ShouldBe((nameof(Auth_SentCodeTypeSms), (string?)null));
    }

    [Test]
    public async Task A_code_request_answered_with_a_finished_authorization_counts_as_signed_in()
    {
        var script = Script().Answer<TL.Methods.Auth_SendCode>(_ => new Auth_SentCodeSuccess
        {
            authorization = new Auth_Authorization { user = new User { id = Self, first_name = "Owner" } },
        });
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        var sent = await connection.SendCodeAsync(PhoneNumber, CancellationToken.None);

        sent.AlreadyAuthorized.ShouldBeTrue();
        sent.PhoneCodeHash.ShouldBeEmpty();
        connection.LatestSession.ShouldNotBeNull();
    }

    [Test]
    public async Task A_code_request_that_demands_a_payment_is_refused()
    {
        var script = Script().Answer<TL.Methods.Auth_SendCode>(_ => new Auth_SentCodePaymentRequired { phone_code_hash = "hash-1" });
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        (await Should.ThrowAsync<TelegramCallException>(() => connection.SendCodeAsync(PhoneNumber, CancellationToken.None)))
            .Kind.ShouldBe(TelegramErrorKind.SignInFailed);
    }

    [Test]
    public async Task A_resend_sends_the_hash_back_and_reports_the_new_delivery()
    {
        var script = Script().Answer<TL.Methods.Auth_ResendCode>(_ => new Auth_SentCode { phone_code_hash = "hash-2", type = new Auth_SentCodeTypeSms() });
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        var sent = await connection.ResendCodeAsync(PhoneNumber, "hash-1", CancellationToken.None);

        script.Sent.OfType<TL.Methods.Auth_ResendCode>().Single().phone_code_hash.ShouldBe("hash-1");
        sent.PhoneCodeHash.ShouldBe("hash-2");
        sent.Delivery.ShouldBe(TelegramCodeDelivery.Sms);
    }

    [Test]
    public async Task A_password_check_that_cannot_be_computed_fails_without_sending_it_and_without_its_text()
    {
        var script = Script().Answer<TL.Methods.Account_GetPassword>(_ => new Account_Password());
        await using var connection = Connection(script, TelegramConnectionPurpose.SignIn);

        var exception = await Should.ThrowAsync<TelegramCallException>(() => connection.CheckPasswordAsync(Marker, CancellationToken.None));

        script.Sent.Select(request => request.GetType().Name).ShouldBe(["Account_GetPassword"]);
        exception.ToString().ShouldNotContain(Marker);
        _logs.AllText.ShouldAllBe(text => !text.Contains(Marker));
    }

    [Test]
    public async Task The_newest_session_the_library_saved_is_kept_and_handed_out_as_a_copy()
    {
        Action<byte[]>? save = null;
        var connection = new WTelegramConnection(
            Request(TelegramConnectionPurpose.Pass),
            new TelegramCallPacer(TimeProvider.System, TimeSpan.Zero),
            new CapturingLogger<WTelegramConnection>(_logs),
            callback =>
            {
                save = callback;
                return new ScriptedTelegramClient(Script(), TelegramConnectionPurpose.Pass, callback);
            });
        await using var _ = connection;

        connection.LatestSession.ShouldBeNull();
        byte[] saved = [3, 4, 5];
        save!([1, 2]);
        save!(saved);
        saved[0] = 9;
        var first = connection.LatestSession!;
        first[1] = 9;

        connection.LatestSession.ShouldBe(new byte[] { 3, 4, 5 });
    }

    [Test]
    public async Task The_log_out_passes_only_through_the_explicit_scope_of_a_removal()
    {
        var script = Script().Answer<TL.Methods.Auth_LogOut>(_ => new Auth_LoggedOut());
        await using var connection = Connection(script, TelegramConnectionPurpose.Removal);

        await connection.LogOutAsync(CancellationToken.None);

        script.Sent.Select(request => request.GetType().Name).ShouldBe(["Auth_LogOut"]);
    }

    [Test]
    public async Task A_pass_connection_cannot_log_out()
    {
        var script = Script().Answer<TL.Methods.Auth_LogOut>(_ => new Auth_LoggedOut());
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);

        (await Should.ThrowAsync<TelegramCallException>(() => connection.LogOutAsync(CancellationToken.None)))
            .Kind.ShouldBe(TelegramErrorKind.MethodRefused);
        script.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task Disposing_twice_is_safe_and_a_call_after_disposing_is_refused()
    {
        var script = Script().Answer<TL.Methods.Users_GetUsers>(_ => new UserBase[] { new User { id = Self } });
        var connection = Connection(script, TelegramConnectionPurpose.Test);

        await connection.DisposeAsync();
        await connection.DisposeAsync();

        await Should.ThrowAsync<ObjectDisposedException>(() => connection.GetSelfAsync(CancellationToken.None));
        script.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task A_client_that_cannot_be_built_fails_every_call_without_its_text_and_still_disposes()
    {
        var connection = new WTelegramConnection(
            Request(TelegramConnectionPurpose.Pass),
            new TelegramCallPacer(TimeProvider.System, TimeSpan.Zero),
            new CapturingLogger<WTelegramConnection>(_logs),
            _ => throw new InvalidOperationException(Marker));

        var connect = await Should.ThrowAsync<TelegramCallException>(() => connection.ConnectAsync(CancellationToken.None));
        var read = await Should.ThrowAsync<TelegramCallException>(() => connection.GetDialogsAsync(null, CancellationToken.None));

        connect.Kind.ShouldBe(TelegramErrorKind.Other);
        read.Kind.ShouldBe(TelegramErrorKind.Other);
        connect.InnerException.ShouldBeNull();
        connect.ToString().ShouldNotContain(Marker);
        _logs.AllText.ShouldAllBe(text => !text.Contains(Marker));
        connection.LatestSession.ShouldBeNull();
        await connection.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Test]
    public async Task A_stored_session_the_library_cannot_load_needs_a_new_sign_in()
    {
        byte[] stored = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20];
        var request = new TelegramConnectionRequest(
            Guid.NewGuid(), ScriptedTelegramClient.TestApiId, ScriptedTelegramClient.TestApiHash, stored, TelegramConnectionPurpose.Pass,
            NotificationReadMode.Preview, selfUserId: Self);
        var connection = new WTelegramConnection(
            request,
            new TelegramCallPacer(TimeProvider.System, TimeSpan.Zero),
            new CapturingLogger<WTelegramConnection>(_logs),
            save => new ScriptedTelegramClient(Script(), TelegramConnectionPurpose.Pass, save, request.Session));
        await using var _ = connection;

        var exception = await Should.ThrowAsync<TelegramCallException>(() => connection.ConnectAsync(CancellationToken.None));

        exception.Kind.ShouldBe(TelegramErrorKind.SignInRequired);
        exception.InnerException.ShouldBeNull();
        _logs.Entries.ShouldAllBe(entry => entry.ExceptionText == null);
    }

    [Test]
    public async Task The_connection_prints_no_credential()
    {
        await using var connection = Connection(Script(), TelegramConnectionPurpose.Pass);

        connection.ToString()!.ShouldNotContain(ScriptedTelegramClient.TestApiHash);
    }

    private async Task AbandonAsync(TaskCompletionSource hold)
    {
        var script = Script(hold).Answer<TL.Methods.Messages_GetHistory>(_ => new Messages_Messages());
        await using var connection = Connection(script, TelegramConnectionPurpose.Pass);
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await Should.ThrowAsync<OperationCanceledException>(() => connection.GetHistoryAfterAsync(AnnaPeer, 1, cancel.Token));
    }

    private static TelegramScript Script(TaskCompletionSource? hold = null) => new() { RefusesLibraryDefaults = true, Hold = hold };

    private WTelegramConnection Connection(TelegramScript script, TelegramConnectionPurpose purpose) =>
        new(
            Request(purpose),
            new TelegramCallPacer(TimeProvider.System, TimeSpan.Zero),
            new CapturingLogger<WTelegramConnection>(_logs),
            save => new ScriptedTelegramClient(script, purpose, save));

    private static TelegramConnectionRequest Request(TelegramConnectionPurpose purpose) =>
        new(Guid.NewGuid(), ScriptedTelegramClient.TestApiId, ScriptedTelegramClient.TestApiHash, null, purpose, NotificationReadMode.Preview, selfUserId: Self);

    private static Message Text(int id) => new() { id = id, date = Sent, message = "x", peer_id = new PeerUser { user_id = Anna } };
}
