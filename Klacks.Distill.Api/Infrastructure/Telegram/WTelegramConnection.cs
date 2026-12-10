// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using TL;
using WTelegram;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// The one real <see cref="ITelegramConnection"/>: one <see cref="ReadOnlyTelegramClient"/> for one purpose, built when the connection
/// is built (network-free) and connected only through <see cref="ReadOnlyTelegramClient.ConnectReadOnlyAsync"/>. Building never throws:
/// when the client cannot be built, every call fails with the mapped kind instead (a stored session the library cannot load is
/// <see cref="TelegramErrorKind.SignInRequired"/>, since only a new sign-in repairs it), so a caller's cleanup always runs. Every Telegram call is
/// paced per <see cref="TelegramConnectionRequest.PacingKey"/> (<see cref="TelegramCallPacer"/>), awaited with the caller's token (the
/// request itself cannot be cancelled, decision D25; an abandoned call's later failure is observed, never left unobserved), and every
/// failure leaves as <see cref="TelegramCallException"/> without an inner exception, so no library or Telegram text escapes: RPC errors
/// through <see cref="TelegramRpcErrors.Map"/>, a refused request as <see cref="TelegramErrorKind.MethodRefused"/> (one error line naming
/// the request type), network and library failures as <see cref="TelegramErrorKind.Unreachable"/>, anything else as
/// <see cref="TelegramErrorKind.Other"/> (one warning line naming the exception type only). Only a cancellation of the caller's own
/// token leaves as <see cref="OperationCanceledException"/>. Every helper is called with every count, offset and id given explicitly
/// (the library's defaults are <c>int.MaxValue</c>). A message page also carries how many message slots Telegram returned and their
/// lowest and highest ids, before mapping and filtering, and the total count Telegram gives for the whole list (<c>count</c> of a
/// partial answer), so the reader decides "end reached" on what Telegram returned, not on what
/// could be mapped. The documented call forms: history "newer than" a cursor (<c>offset_id</c> =
/// cursor + 1, <c>add_offset</c> = −page, <c>limit</c> = page, <c>min_id</c> = cursor; core.telegram.org/api/offsets), the history
/// "up to a message" (<c>offset_id</c> = the message id + 1, <c>add_offset</c> = 0: the message and the older ones, newest first; a deleted
/// message gives the next older one, so the caller checks the first id), the history
/// "sent before a date" (<c>offset_date</c> = the date, <c>limit</c> = what the caller asks for; "results are ordered by date
/// (descending)", so these are the newest messages before it), the mention search with <c>inputMessagesFilterMyMentions</c> and an empty query,
/// the chat list of folder 0 without pinned chats (a page is the end of the list only when Telegram answers with the whole list or a
/// short slice; the next page starts after the last chat of the page Distill can address whose top message came with a date, since a
/// date offset of 0 asks Telegram for the top of the list again; a page without such a chat has no next page and is not the end), the
/// pinned chats of folder 0 (each chat with Telegram's <c>read_inbox_max_id</c> and whether its top message is the owner's own, for the
/// read state of chat notes, feature F37), the own user
/// by an explicit <c>inputUserSelf</c>. The
/// sign-in is explicit (decision D4): send code (a finished authorization in its answer counts as signed in, a payment demand is a
/// refusal), resend, sign in (a <c>SESSION_PASSWORD_NEEDED</c> answer is the password step; a sign-up answer is never followed), the
/// two-step password by SRP, then <c>LoginAlreadyDone</c>. The log-out runs only inside the client's explicit log-out scope. The
/// session bytes the library saves are kept in memory as a copy and handed out as a copy (<see cref="LatestSession"/>). Disposing is
/// idempotent. Message text is read only by <see cref="TelegramMessageMapper"/>.
/// </summary>
public sealed class WTelegramConnection : ITelegramConnection
{
    private const int NoOffset = 0;
    private const int FirstNewerOffset = 1;
    private const long NoHash = 0;

    private readonly TelegramConnectionRequest _request;
    private readonly TelegramCallPacer _pacer;
    private readonly ILogger<WTelegramConnection> _logger;
    private readonly ReadOnlyTelegramClient? _built;
    private readonly TelegramErrorKind? _buildFailure;
    private readonly Lock _sessionGate = new();
    private byte[]? _latestSession;
    private int _disposed;

    /// <param name="request">What the connection is for: credentials, stored session, purpose, read mode, own user id</param>
    /// <param name="pacer">Spaces the calls of one pacing key</param>
    /// <param name="logger">Logs request type names, error kinds and exception type names only</param>
    /// <param name="createClient">Creates the read-only client with the session callback; a test passes a scripted client</param>
    public WTelegramConnection(
        TelegramConnectionRequest request,
        TelegramCallPacer pacer,
        ILogger<WTelegramConnection> logger,
        Func<Action<byte[]>, ReadOnlyTelegramClient> createClient)
    {
        _request = request;
        _pacer = pacer;
        _logger = logger;
        try
        {
            _built = createClient(SaveSession);
        }
        catch (Exception exception) when (request.Session is not null)
        {
            _buildFailure = TelegramErrorKind.SignInRequired;
            _logger.LogWarning(
                "The stored Telegram session could not be loaded ({ExceptionType}): {Kind}", exception.GetType().Name, _buildFailure);
        }
        catch (Exception exception)
        {
            _buildFailure = Failure(exception).Kind;
        }
    }

    private ReadOnlyTelegramClient Client => _built!;

    public byte[]? LatestSession
    {
        get
        {
            lock (_sessionGate)
            {
                return _latestSession?.ToArray();
            }
        }
    }

    public Task ConnectAsync(CancellationToken cancellationToken) =>
        CallAsync(
            async () =>
            {
                await Client.ConnectReadOnlyAsync();
                return true;
            },
            paced: false,
            cancellationToken);

    public async Task<TelegramSentCode> SendCodeAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        var sent = await CallAsync(
            () => Client.Auth_SendCode(phoneNumber, _request.ApiId, _request.ApiHash, new CodeSettings()), paced: true, cancellationToken);
        return await SentCodeOfAsync(sent, cancellationToken);
    }

    public async Task<TelegramSentCode> ResendCodeAsync(string phoneNumber, string phoneCodeHash, CancellationToken cancellationToken)
    {
        var sent = await CallAsync(
            () => Client.Auth_ResendCode(phoneNumber, phoneCodeHash, null), paced: true, cancellationToken);
        return await SentCodeOfAsync(sent, cancellationToken);
    }

    public async Task<TelegramAuthorizationStep> SignInAsync(
        string phoneNumber, string phoneCodeHash, string code, CancellationToken cancellationToken)
    {
        Auth_AuthorizationBase authorization;
        try
        {
            authorization = await CallAsync(
                () => Client.Auth_SignIn(phoneNumber, phoneCodeHash, code, null), paced: true, cancellationToken);
        }
        catch (TelegramCallException exception) when (exception.Kind == TelegramErrorKind.PasswordNeeded)
        {
            return TelegramAuthorizationStep.PasswordRequired;
        }

        return await CompleteAsync(authorization, cancellationToken);
    }

    public async Task<TelegramAuthorizationStep> CheckPasswordAsync(string password, CancellationToken cancellationToken)
    {
        var settings = await CallAsync(() => Client.Account_GetPassword(), paced: true, cancellationToken);
        var check = await CallAsync(() => WTelegram.Client.InputCheckPassword(settings, password), paced: false, cancellationToken);
        var authorization = await CallAsync(() => Client.Auth_CheckPassword(check), paced: true, cancellationToken);
        return await CompleteAsync(authorization, cancellationToken);
    }

    public async Task<TelegramSelf> GetSelfAsync(CancellationToken cancellationToken)
    {
        var users = await CallAsync(() => Client.Users_GetUsers([new InputUserSelf()]), paced: true, cancellationToken);
        if (users?.OfType<User>().FirstOrDefault(user => user.id > 0) is not { } self)
        {
            throw new TelegramCallException(TelegramErrorKind.SignInRequired);
        }

        var phone = self.phone ?? string.Empty;
        var lastDigits = phone.Length >= TelegramDefaults.PhoneLastDigits && phone.All(char.IsAsciiDigit)
            ? phone[^TelegramDefaults.PhoneLastDigits..]
            : string.Empty;
        return new TelegramSelf(self.id, TextSanitizer.CleanName(self.first_name, TelegramDefaults.MaxNameChars), lastDigits);
    }

    public async Task<TelegramDialogPage> GetDialogsAsync(TelegramDialogOffset? offset, CancellationToken cancellationToken)
    {
        var result = await CallAsync(
            () => Client.Messages_GetDialogs(
                offset_date: offset?.DateUtc ?? default,
                offset_id: offset?.MessageId ?? NoOffset,
                offset_peer: offset is null ? null : TelegramTlMapper.InputOf(offset.Peer),
                limit: TelegramDefaults.DialogPageSize,
                hash: NoHash,
                folder_id: TelegramDefaults.MainFolderId,
                exclude_pinned: true),
            paced: true,
            cancellationToken);
        return result switch
        {
            Messages_DialogsSlice slice => PageOf(slice.dialogs, slice.messages, slice.users, slice.chats, pinned: false, mayHaveMore: true),
            Messages_Dialogs all => PageOf(all.dialogs, all.messages, all.users, all.chats, pinned: false, mayHaveMore: false),
            _ => EmptyDialogPage(),
        };
    }

    public async Task<TelegramDialogPage> GetPinnedDialogsAsync(CancellationToken cancellationToken)
    {
        var result = await CallAsync(
            () => Client.Messages_GetPinnedDialogs(TelegramDefaults.MainFolderId), paced: true, cancellationToken);
        return result is null
            ? EmptyDialogPage()
            : PageOf(result.dialogs, result.messages, result.users, result.chats, pinned: true, mayHaveMore: false);
    }

    public async Task<TelegramMessagePage> GetHistoryBeforeAsync(
        TelegramPeer peer, DateTime beforeUtc, int limit, CancellationToken cancellationToken)
    {
        var result = await CallAsync(
            () => Client.Messages_GetHistory(
                TelegramTlMapper.InputOf(peer),
                offset_id: NoOffset,
                offset_date: beforeUtc,
                add_offset: NoOffset,
                limit: limit,
                max_id: NoOffset,
                min_id: NoOffset,
                hash: NoHash),
            paced: true,
            cancellationToken);
        var page = MessagePageOf(result);
        return page with { Messages = page.Messages.OrderByDescending(message => message.Id).ToList() };
    }

    public async Task<TelegramMessagePage> GetHistoryAfterAsync(TelegramPeer peer, int afterId, CancellationToken cancellationToken)
    {
        var result = await CallAsync(
            () => Client.Messages_GetHistory(
                TelegramTlMapper.InputOf(peer),
                offset_id: afterId + FirstNewerOffset,
                offset_date: default,
                add_offset: -TelegramDefaults.HistoryPageSize,
                limit: TelegramDefaults.HistoryPageSize,
                max_id: NoOffset,
                min_id: afterId,
                hash: NoHash),
            paced: true,
            cancellationToken);
        var page = MessagePageOf(result);
        return page with { Messages = page.Messages.Where(message => message.Id > afterId).OrderBy(message => message.Id).ToList() };
    }

    public async Task<TelegramMessagePage> GetHistoryUpToAsync(TelegramPeer peer, int messageId, int limit, CancellationToken cancellationToken)
    {
        var result = await CallAsync(
            () => Client.Messages_GetHistory(
                TelegramTlMapper.InputOf(peer),
                offset_id: messageId + FirstNewerOffset,
                offset_date: default,
                add_offset: NoOffset,
                limit: limit,
                max_id: NoOffset,
                min_id: NoOffset,
                hash: NoHash),
            paced: true,
            cancellationToken);
        var page = MessagePageOf(result);
        return page with { Messages = page.Messages.Where(message => message.Id <= messageId).OrderByDescending(message => message.Id).ToList() };
    }

    public async Task<TelegramMessagePage> SearchMentionsAsync(
        TelegramPeer peer, int afterId, int belowId, DateTime? sinceUtc, CancellationToken cancellationToken)
    {
        var result = await CallAsync(
            () => Client.Messages_Search(
                TelegramTlMapper.InputOf(peer),
                string.Empty,
                new InputMessagesFilterMyMentions(),
                min_date: sinceUtc ?? default,
                max_date: default,
                offset_id: belowId,
                add_offset: NoOffset,
                limit: TelegramDefaults.HistoryPageSize,
                max_id: NoOffset,
                min_id: afterId,
                hash: NoHash,
                from_id: null,
                top_msg_id: null,
                saved_peer_id: null,
                saved_reaction: null),
            paced: true,
            cancellationToken);
        var page = MessagePageOf(result);
        return page with
        {
            Messages = page.Messages.Where(message => message.Id > afterId && (belowId == NoOffset || message.Id < belowId))
                .OrderByDescending(message => message.Id)
                .ToList(),
        };
    }

    public Task LogOutAsync(CancellationToken cancellationToken) =>
        CallAsync(() => Client.InLogOutScopeAsync(() => Client.Auth_LogOut()), paced: true, cancellationToken);

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        try
        {
            _built?.Dispose();
        }
        catch (Exception exception)
        {
            _logger.LogWarning("Disposing a Telegram connection failed with {ExceptionType}", exception.GetType().Name);
        }

        return ValueTask.CompletedTask;
    }

    private void SaveSession(byte[] session)
    {
        lock (_sessionGate)
        {
            _latestSession = session.ToArray();
        }
    }

    private async Task<TelegramSentCode> SentCodeOfAsync(Auth_SentCodeBase sent, CancellationToken cancellationToken)
    {
        switch (sent)
        {
            case Auth_SentCode code:
                return new TelegramSentCode(
                    code.phone_code_hash ?? string.Empty,
                    DeliveryOf(code.type),
                    code.type is Auth_SentCodeTypeSetUpEmailRequired,
                    codeType: code.type?.GetType().Name,
                    nextCodeType: code.flags.HasFlag(Auth_SentCode.Flags.has_next_type) ? code.next_type.ToString() : null);
            case Auth_SentCodeSuccess { authorization: Auth_Authorization { user: User } authorization }:
                await CompleteAsync(authorization, cancellationToken);
                return new TelegramSentCode(string.Empty, TelegramCodeDelivery.Other, false, alreadyAuthorized: true);
            default:
                throw new TelegramCallException(TelegramErrorKind.SignInFailed);
        }
    }

    private static TelegramCodeDelivery DeliveryOf(Auth_SentCodeType? type) => type switch
    {
        Auth_SentCodeTypeApp => TelegramCodeDelivery.App,
        Auth_SentCodeTypeSms or Auth_SentCodeTypeSmsWord or Auth_SentCodeTypeSmsPhrase or Auth_SentCodeTypeFirebaseSms =>
            TelegramCodeDelivery.Sms,
        _ => TelegramCodeDelivery.Other,
    };

    private async Task<TelegramAuthorizationStep> CompleteAsync(Auth_AuthorizationBase? authorization, CancellationToken cancellationToken)
    {
        switch (authorization)
        {
            case Auth_Authorization { user: User } signedIn:
                await CallAsync(() => Task.FromResult(Client.LoginAlreadyDone(signedIn)), paced: false, cancellationToken);
                return TelegramAuthorizationStep.Authorized;
            case Auth_AuthorizationSignUpRequired:
                return TelegramAuthorizationStep.SignUpRequired;
            default:
                throw new TelegramCallException(TelegramErrorKind.SignInFailed);
        }
    }

    private TelegramDialogPage PageOf(
        DialogBase[]? dialogs,
        MessageBase[]? messages,
        Dictionary<long, User>? users,
        Dictionary<long, ChatBase>? chats,
        bool pinned,
        bool mayHaveMore)
    {
        var rawDialogs = dialogs ?? [];
        var tops = new Dictionary<(TelegramPeerKind, long, int), DateTime>();
        var outgoingTops = new HashSet<(TelegramPeerKind, long, int)>();
        foreach (var message in messages ?? [])
        {
            if (LookupOf(PeerOf(message)) is { } peerKey)
            {
                tops.TryAdd((peerKey.Kind, peerKey.Id, IdOf(message)), DateOf(message));
                if (IsOutgoing(message))
                {
                    outgoingTops.Add((peerKey.Kind, peerKey.Id, IdOf(message)));
                }
            }
        }

        var mapped = new List<TelegramDialog>(rawDialogs.Length);
        TelegramDialogOffset? next = null;
        foreach (var dialog in rawDialogs.OfType<Dialog>())
        {
            if (TelegramTlMapper.PeerOf(dialog.peer, users, chats) is not { } peer)
            {
                continue;
            }

            var topUtc = LookupOf(dialog.peer) is { } lookup && tops.TryGetValue((lookup.Kind, lookup.Id, dialog.top_message), out var date)
                ? TelegramTlMapper.Utc(date)
                : DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
            mapped.Add(new TelegramDialog(
                peer,
                dialog.top_message,
                topUtc,
                dialog.folder_id,
                dialog.unread_mentions_count,
                pinned || dialog.flags.HasFlag(Dialog.Flags.pinned),
                dialog.read_inbox_max_id,
                LookupOf(dialog.peer) is { } top && outgoingTops.Contains((top.Kind, top.Id, dialog.top_message))));
            if (topUtc != DateTime.MinValue)
            {
                next = new TelegramDialogOffset(topUtc, dialog.top_message, peer);
            }
        }

        var hasMore = mayHaveMore && rawDialogs.Length >= TelegramDefaults.DialogPageSize;
        return new TelegramDialogPage(
            mapped, TelegramTlMapper.Users(users, _request.SelfUserId), TelegramTlMapper.Chats(chats), hasMore ? next : null, !hasMore);
    }

    private TelegramMessagePage MessagePageOf(Messages_MessagesBase? result)
    {
        var (messages, users) = MessagesAndUsersOf(result);
        var totalCount = result switch
        {
            Messages_MessagesSlice slice => slice.count,
            Messages_ChannelMessages channel => channel.count,
            _ => messages.Length,
        };
        var returnedIds = messages.Select(IdOf).Where(id => id > NoOffset).ToList();
        return new TelegramMessagePage(
            messages.Select(message => TelegramMessageMapper.ToInfo(message, _request.SelfUserId, _request.ReadMode))
                .OfType<TelegramMessageInfo>()
                .ToList(),
            TelegramTlMapper.Users(users, _request.SelfUserId),
            messages.Length,
            returnedIds.DefaultIfEmpty(NoOffset).Min(),
            returnedIds.DefaultIfEmpty(NoOffset).Max(),
            totalCount,
            messages.Where(message => IdOf(message) > NoOffset)
                .Select(message => new TelegramMessageSlot(IdOf(message), TelegramTlMapper.Utc(DateOf(message))))
                .ToList());
    }

    private static (MessageBase[] Messages, Dictionary<long, User>? Users) MessagesAndUsersOf(Messages_MessagesBase? result) => result switch
    {
        Messages_Messages messages => (messages.messages ?? [], messages.users),
        Messages_ChannelMessages channel => (channel.messages ?? [], channel.users),
        _ => ([], null),
    };

    private static bool IsOutgoing(MessageBase? message) => message is Message text && text.flags.HasFlag(Message.Flags.out_);

    private static int IdOf(MessageBase? message) => message switch
    {
        Message text => text.id,
        MessageService service => service.id,
        MessageEmpty empty => empty.id,
        _ => NoOffset,
    };

    private static DateTime DateOf(MessageBase? message) => message switch
    {
        Message text => text.date,
        MessageService service => service.date,
        _ => DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc),
    };

    private static Peer? PeerOf(MessageBase? message) => message switch
    {
        Message text => text.peer_id,
        MessageService service => service.peer_id,
        MessageEmpty empty => empty.peer_id,
        _ => null,
    };

    private static (TelegramPeerKind Kind, long Id)? LookupOf(Peer? peer) => peer switch
    {
        PeerUser user => (TelegramPeerKind.User, user.user_id),
        PeerChat chat => (TelegramPeerKind.BasicGroup, chat.chat_id),
        PeerChannel channel => (TelegramPeerKind.Channel, channel.channel_id),
        _ => null,
    };

    private static TelegramDialogPage EmptyDialogPage() =>
        new([], new Dictionary<long, TelegramUserInfo>(), new Dictionary<string, TelegramChatInfo>(StringComparer.Ordinal), null, true);

    private async Task<T> CallAsync<T>(Func<Task<T>> call, bool paced, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_buildFailure is { } buildFailure)
        {
            throw new TelegramCallException(buildFailure);
        }

        if (paced)
        {
            await _pacer.WaitTurnAsync(_request.PacingKey, cancellationToken);
        }

        Task<T> pending;
        try
        {
            pending = call();
        }
        catch (Exception exception)
        {
            throw Failure(exception);
        }

        try
        {
            return await pending.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Observe(pending);
            throw;
        }
        catch (Exception exception)
        {
            throw Failure(exception);
        }
    }

    private static void Observe(Task pending) =>
        pending.ContinueWith(
            static abandoned => _ = abandoned.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    private TelegramCallException Failure(Exception exception)
    {
        switch (exception)
        {
            case TelegramCallException known:
                return known;
            case RpcException rpc:
                return TelegramRpcErrors.Map(rpc.Code, rpc.Message, rpc.X);
            case TelegramMethodRefusedException refused:
                _logger.LogError("Telegram request {RequestName} was refused by the read-only allow-list", refused.RequestName);
                return new TelegramCallException(TelegramErrorKind.MethodRefused);
            case WTException or IOException or System.Net.Sockets.SocketException or TimeoutException or OperationCanceledException:
                _logger.LogWarning("Telegram call failed: {Kind} ({ExceptionType})", TelegramErrorKind.Unreachable, exception.GetType().Name);
                return new TelegramCallException(TelegramErrorKind.Unreachable);
            default:
                _logger.LogWarning("Telegram call failed: {Kind} ({ExceptionType})", TelegramErrorKind.Other, exception.GetType().Name);
                return new TelegramCallException(TelegramErrorKind.Other);
        }
    }
}
