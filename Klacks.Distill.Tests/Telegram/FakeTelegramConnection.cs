// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Telegram;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// A Telegram connection over the in-memory <see cref="FakeTelegram"/>. It never reaches the network. It applies the preview rule of
/// the real mapper (the preview, the capped body or nothing by the request's read mode; a message with a raw TL message goes
/// through the real <see cref="TelegramMessageMapper"/>, and one it cannot map still counts in the page's returned count and ids, as
/// a slot Telegram returned), waits for the world's pacer before every chat-list, history and search call
/// when one is set, and counts open connections, so a test can
/// prove that one session is never used twice at the same time. A held own-user or log-out call ends with a cancellation when the
/// caller's token is cancelled, as the real wrapper's wait on the library's request does (the held sign-in and password calls do not:
/// they are awaited without a token). Like the real wrapper, a call after disposal throws
/// <see cref="ObjectDisposedException"/>; reading <see cref="LatestSession"/> stays possible.
/// </summary>
internal sealed class FakeTelegramConnection : ITelegramConnection
{
    internal const string Connect = "connect";
    internal const string Dialogs = "dialogs";
    internal const string Pinned = "pinned";
    internal const string Backlog = "backlog";
    internal const string History = "history";
    internal const string HistoryUpTo = "historyUpTo";
    internal const string Search = "search";
    internal const string GetSelf = "self";
    internal const string SendCode = "sendCode";
    internal const string ResendCode = "resendCode";
    internal const string SignIn = "signIn";
    internal const string Password = "password";
    internal const string LogOut = "logOut";

    private readonly FakeTelegram _world;
    private readonly TelegramConnectionRequest _request;
    private bool _open;
    private bool _disposed;

    internal FakeTelegramConnection(FakeTelegram world, TelegramConnectionRequest request)
    {
        _world = world;
        _request = request;
    }

    public byte[]? LatestSession { get; private set; }

    public Task ConnectAsync(CancellationToken cancellationToken)
    {
        _world.ConnectTokenCanBeCancelled.Add(cancellationToken.CanBeCanceled);
        Record(Connect, string.Empty, cancellationToken);
        _open = true;
        _world.OpenConnections++;
        _world.MaxOpenConnections = Math.Max(_world.MaxOpenConnections, _world.OpenConnections);
        LatestSession = _world.SessionAfterConnect?.ToArray();
        return Task.CompletedTask;
    }

    public Task<TelegramSentCode> SendCodeAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        Record(SendCode, string.Empty, cancellationToken);
        return Task.FromResult(_world.SendCode(phoneNumber));
    }

    public Task<TelegramSentCode> ResendCodeAsync(string phoneNumber, string phoneCodeHash, CancellationToken cancellationToken)
    {
        Record(ResendCode, string.Empty, cancellationToken);
        return Task.FromResult(_world.SendCode(phoneNumber));
    }

    public async Task<TelegramAuthorizationStep> SignInAsync(
        string phoneNumber, string phoneCodeHash, string code, CancellationToken cancellationToken)
    {
        Record(SignIn, string.Empty, cancellationToken);
        if (_world.HoldSignIn is { } hold)
        {
            await hold;
            cancellationToken.ThrowIfCancellationRequested();
        }

        return _world.SignIn(code);
    }

    public async Task<TelegramAuthorizationStep> CheckPasswordAsync(string password, CancellationToken cancellationToken)
    {
        Record(Password, string.Empty, cancellationToken);
        if (_world.HoldPassword is { } hold)
        {
            await hold;
            cancellationToken.ThrowIfCancellationRequested();
        }

        return _world.CheckPassword(password);
    }

    public async Task<TelegramSelf> GetSelfAsync(CancellationToken cancellationToken)
    {
        Record(GetSelf, string.Empty, cancellationToken);
        if (_world.HoldSelf is { } hold)
        {
            await hold.WaitAsync(cancellationToken);
        }

        return _world.Self;
    }

    public async Task<TelegramDialogPage> GetDialogsAsync(TelegramDialogOffset? offset, CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);
        Record(Dialogs, string.Empty, cancellationToken);
        _world.DialogOffsets.Add(offset);
        var ordered = MainList().Where(chat => !chat.IsPinned)
            .OrderByDescending(chat => chat.TopUtc).ThenByDescending(chat => chat.TopId).ThenBy(chat => chat.Peer.Kind).ThenBy(chat => chat.Peer.Id)
            .ToList();
        var start = offset is null || offset.DateUtc == DateTime.MinValue ? 0 : ordered.FindIndex(chat => ComesAfter(chat, offset));
        start = start < 0 ? ordered.Count : start;
        var page = ordered.Skip(start).Take(TelegramDefaults.DialogPageSize).ToList();
        var lastDated = page.LastOrDefault(chat => !chat.TopDateMissing);
        var reachedEnd = start + page.Count >= ordered.Count;
        var next = !reachedEnd && lastDated is not null && !_world.ChatListWithoutOffsets
            ? new TelegramDialogOffset(lastDated.TopUtc, lastDated.TopId, lastDated.Peer)
            : null;
        return PageOf(page, next, reachedEnd);
    }

    public async Task<TelegramDialogPage> GetPinnedDialogsAsync(CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);
        Record(Pinned, string.Empty, cancellationToken);
        return PageOf(MainList().Where(chat => chat.IsPinned).ToList(), null, true);
    }

    public async Task<TelegramMessagePage> GetHistoryBeforeAsync(
        TelegramPeer peer, DateTime beforeUtc, int limit, CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);
        Record(Backlog, peer.Key, cancellationToken);
        var reachUtc = beforeUtc.AddSeconds(_world.BacklogOverreachSeconds);
        var messages = _world.Chats[peer.Key].Messages.Where(message => message.DateUtc < reachUtc)
            .OrderByDescending(message => message.Id).Take(limit).ToList();
        return PageOf(Backlog, peer.Key, messages);
    }

    public async Task<TelegramMessagePage> GetHistoryAfterAsync(TelegramPeer peer, int afterId, CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);
        Record(History, peer.Key, cancellationToken);
        var messages = _world.Chats[peer.Key].Messages.Where(message => message.Id > afterId)
            .OrderBy(message => message.Id).Take(TelegramDefaults.HistoryPageSize).ToList();
        return PageOf(History, peer.Key, messages);
    }

    public async Task<TelegramMessagePage> GetHistoryUpToAsync(TelegramPeer peer, int messageId, int limit, CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);
        Record(HistoryUpTo, peer.Key, cancellationToken);
        var messages = _world.Chats[peer.Key].Messages.Where(message => message.Id <= messageId)
            .OrderByDescending(message => message.Id).Take(limit).ToList();
        return PageOf(HistoryUpTo, peer.Key, messages);
    }

    public async Task<TelegramMessagePage> SearchMentionsAsync(
        TelegramPeer peer, int afterId, int belowId, DateTime? sinceUtc, CancellationToken cancellationToken)
    {
        await PaceAsync(cancellationToken);
        Record(Search, peer.Key, cancellationToken);
        var matching = _world.Chats[peer.Key].Messages
            .Where(message => message.FoundByMentionSearch && message.Id > afterId && (sinceUtc is null || message.DateUtc >= sinceUtc))
            .ToList();
        var messages = matching.Where(message => belowId == 0 || message.Id < belowId)
            .OrderByDescending(message => message.Id).Take(TelegramDefaults.HistoryPageSize).ToList();
        return PageOf(Search, peer.Key, messages, matching.Count);
    }

    public async Task LogOutAsync(CancellationToken cancellationToken)
    {
        _world.LogOutTokenCanBeCancelled.Add(cancellationToken.CanBeCanceled);
        Record(LogOut, string.Empty, cancellationToken);
        if (_world.HoldLogOut is { } hold)
        {
            await hold.WaitAsync(cancellationToken);
        }

        if (_world.LogOutFailure is { } failure)
        {
            throw failure;
        }

        _world.LogOuts++;
        _world.LoggedOutPacingKeys.Add(_request.PacingKey);
    }

    public ValueTask DisposeAsync()
    {
        _disposed = true;
        _world.DisposeCalls[_request.PacingKey] = _world.DisposeCalls.GetValueOrDefault(_request.PacingKey) + 1;
        _world.FirstDispose.TrySetResult(_request.PacingKey);
        _world.WhenDisposed?.Invoke(_request.PacingKey);
        if (_world.SessionAfterDispose is { } saved)
        {
            LatestSession = saved.ToArray();
        }

        if (_open)
        {
            _open = false;
            _world.OpenConnections--;
        }

        return ValueTask.CompletedTask;
    }

    private void Record(string call, string peerKey, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _world.Record(call, peerKey, cancellationToken);
    }

    private static bool ComesAfter(FakeTelegramChat chat, TelegramDialogOffset offset) =>
        chat.TopUtc < offset.DateUtc
        || (chat.TopUtc == offset.DateUtc && chat.TopId < offset.MessageId)
        || (chat.TopUtc == offset.DateUtc && chat.TopId == offset.MessageId
            && (chat.Peer.Kind > offset.Peer.Kind || (chat.Peer.Kind == offset.Peer.Kind && chat.Peer.Id > offset.Peer.Id)));

    private IEnumerable<FakeTelegramChat> MainList() =>
        _world.Chats.Values.Where(chat => chat.Messages.Count > 0);

    private TelegramDialogPage PageOf(IReadOnlyList<FakeTelegramChat> chats, TelegramDialogOffset? next, bool reachedEnd) =>
        new(
            chats.Select(chat => new TelegramDialog(
                chat.Peer, chat.TopId, chat.ReportedTopUtc, chat.FolderId, 0, chat.IsPinned, chat.ReadInboxMaxId, chat.TopOutgoing)).ToList(),
            new Dictionary<long, TelegramUserInfo>(_world.Users),
            chats.Where(chat => chat.Peer.Kind != TelegramPeerKind.User && chat.Peer.Kind != TelegramPeerKind.Channel)
                .ToDictionary(chat => chat.Peer.Key, chat => new TelegramChatInfo(chat.Peer.Key, chat.Title, false), StringComparer.Ordinal),
            next,
            reachedEnd);

    private TelegramMessagePage PageOf(string call, string peerKey, IReadOnlyList<FakeTelegramMessage> messages, int? totalCount = null)
    {
        _world.Fetched.AddRange(messages.Select(message => new FakeTelegramFetch(call, peerKey, message.Id, message.DateUtc)));
        return new TelegramMessagePage(
            messages.Select(InfoOf).OfType<TelegramMessageInfo>().ToList(),
            new Dictionary<long, TelegramUserInfo>(_world.Users),
            messages.Count,
            messages.Select(message => message.Id).DefaultIfEmpty(0).Min(),
            messages.Select(message => message.Id).DefaultIfEmpty(0).Max(),
            totalCount ?? messages.Count,
            messages.Select(message => new TelegramMessageSlot(message.Id, message.DateUtc)).ToList());
    }

    private TelegramMessageInfo? InfoOf(FakeTelegramMessage message) =>
        message.Raw is { } raw
            ? TelegramMessageMapper.ToInfo(raw, _request.SelfUserId, _request.ReadMode)
            : new TelegramMessageInfo(
                message.Id, message.DateUtc, message.SenderUserId, message.Outgoing, message.IsService, message.MentionsSelf, message.IsReply,
                TelegramMessageMapper.TextOf(message.Text, NotifyPreview.Build(message.Text), _request.ReadMode),
                NotifyPreview.Build(message.Text).Length == 0 ? message.ContentLabel : null,
                message.ReplyToId);

    private Task PaceAsync(CancellationToken cancellationToken) =>
        _world.Pacer?.WaitTurnAsync(_request.PacingKey, cancellationToken) ?? Task.CompletedTask;
}
