// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// The world behind <see cref="FakeTelegramConnection"/>: chats, users, the sign-in answers, failures to inject (the next call of a
/// kind, or its n-th call counted over all connections: <see cref="FailOn"/>), a chat list whose pages name no chat to continue after
/// (<see cref="ChatListWithoutOffsets"/>), an optional <see cref="Pacer"/> every chat-list, history and search call waits for (as in
/// the real wrapper), a log of every call (name and peer key), of every chat-list offset (<see cref="DialogOffsets"/>) and of every
/// message a call handed out (<see cref="Fetched"/>). It follows the documented semantics the real wrapper relies on: the chat list
/// newest first in pages of <see cref="TelegramDefaults.DialogPageSize"/>, paged as Telegram pages it (assumed): strictly after the
/// offset's top date, then its top id, then its chat, by the real top date even where the list shows none, and from the top again for
/// an offset date of 0; the next page starts after the last chat of a page that shows a date, as the real wrapper does, the history "newer than" a cursor as the next page oldest first, the history before a
/// date as the newest messages sent strictly before it, newest first (or, to test a reader that must not trust that, also up to
/// <see cref="BacklogOverreachSeconds"/> after it), the mention search newest first below an id and above a cursor,
/// with a total count of every match above the cursor (assumed: Telegram's count honours <c>min_id</c> and <c>min_date</c>). A channel is keyed <c>c</c> + id here
/// only, because a channel has no peer key in Distill.
/// </summary>
internal sealed class FakeTelegram
{
    internal const long SelfUserId = 1000;
    internal const string ChannelKeyPrefix = "c";

    internal Dictionary<string, FakeTelegramChat> Chats { get; } = new(StringComparer.Ordinal);

    internal Dictionary<long, TelegramUserInfo> Users { get; } = new() { [SelfUserId] = new TelegramUserInfo(SelfUserId, "Owner", false, true) };

    internal List<string> Calls { get; } = [];

    internal List<FakeTelegramFetch> Fetched { get; } = [];

    internal List<TelegramConnectionRequest> Requests { get; } = [];

    internal List<TelegramDialogOffset?> DialogOffsets { get; } = [];

    internal Dictionary<string, Queue<TelegramCallException>> Failures { get; } = new(StringComparer.Ordinal);

    internal Dictionary<(string Call, int Occurrence), TelegramCallException> FailuresAt { get; } = [];

    internal Dictionary<string, int> CallCounts { get; } = new(StringComparer.Ordinal);

    internal TelegramCallPacer? Pacer { get; set; }

    internal Func<string, bool>? CancelWhen { get; set; }

    internal bool ChatListWithoutOffsets { get; set; }

    internal int BacklogOverreachSeconds { get; set; }

    internal byte[]? SessionAfterConnect { get; set; }

    internal byte[]? SessionAfterDispose { get; set; }

    internal int LogOuts { get; set; }

    internal List<Guid> LoggedOutPacingKeys { get; } = [];

    internal Dictionary<Guid, int> DisposeCalls { get; } = [];

    internal TaskCompletionSource<Guid> FirstDispose { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal Action<Guid>? WhenDisposed { get; set; }

    internal Task? HoldSignIn { get; set; }

    internal Task? HoldPassword { get; set; }

    internal Task? HoldSelf { get; set; }

    internal Task? HoldLogOut { get; set; }

    internal List<bool> LogOutTokenCanBeCancelled { get; } = [];

    internal List<bool> ConnectTokenCanBeCancelled { get; } = [];

    internal Exception? LogOutFailure { get; set; }

    internal TelegramSelf Self { get; set; } = new(SelfUserId, "Owner", "42");

    internal Func<string, TelegramSentCode> SendCode { get; set; } = _ => new TelegramSentCode("hash-1", TelegramCodeDelivery.App, false);

    internal Func<string, TelegramAuthorizationStep> SignIn { get; set; } = _ => TelegramAuthorizationStep.Authorized;

    internal Func<string, TelegramAuthorizationStep> CheckPassword { get; set; } = _ => TelegramAuthorizationStep.Authorized;

    internal int OpenConnections { get; set; }

    internal int MaxOpenConnections { get; set; }

    internal FakeTelegramChat AddPrivate(long userId, string name, bool isBot = false)
    {
        Users[userId] = new TelegramUserInfo(userId, name, isBot, userId == SelfUserId);
        var chat = new FakeTelegramChat(new TelegramPeer(TelegramPeerKind.User, userId, userId + 1));
        Chats[chat.Peer.Key] = chat;
        return chat;
    }

    internal FakeTelegramChat AddGroup(TelegramPeerKind kind, long id, string title)
    {
        var chat = new FakeTelegramChat(new TelegramPeer(kind, id, id + 1), title);
        Chats[KeyOf(chat.Peer)] = chat;
        return chat;
    }

    internal void AddUser(long userId, string name, bool isBot = false) => Users[userId] = new TelegramUserInfo(userId, name, isBot, false);

    internal void FailNext(string call, TelegramCallException exception)
    {
        if (!Failures.TryGetValue(call, out var queue))
        {
            queue = new Queue<TelegramCallException>();
            Failures[call] = queue;
        }

        queue.Enqueue(exception);
    }

    internal void FailOn(string call, int occurrence, TelegramCallException exception) => FailuresAt[(call, occurrence)] = exception;

    internal int CallCount(string call) => Calls.Count(entry => entry.StartsWith(call, StringComparison.Ordinal));

    internal static string KeyOf(TelegramPeer peer) => peer.Kind == TelegramPeerKind.Channel ? ChannelKeyPrefix + peer.Id : peer.Key;

    internal void Record(string call, string peerKey, CancellationToken cancellationToken)
    {
        Calls.Add(peerKey.Length == 0 ? call : $"{call}:{peerKey}");
        var occurrence = CallCounts.GetValueOrDefault(call) + 1;
        CallCounts[call] = occurrence;
        if (CancelWhen?.Invoke(call) == true)
        {
            throw new OperationCanceledException(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (Failures.TryGetValue(call, out var queue) && queue.Count > 0)
        {
            throw queue.Dequeue();
        }

        if (FailuresAt.Remove((call, occurrence), out var failure))
        {
            throw failure;
        }

        if (Chats.TryGetValue(peerKey, out var chat) && chat.Gone)
        {
            throw new TelegramCallException(TelegramErrorKind.PeerGone);
        }
    }
}
