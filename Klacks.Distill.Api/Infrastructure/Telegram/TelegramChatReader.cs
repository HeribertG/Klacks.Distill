// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Reads what is addressed to the owner in one Telegram account, read-only (owner decisions 1 to 4; reading steps
/// of plan 1g1, Task 7): private chats forward from their cursors (the first read of a private chat, without a cursor yet, takes in
/// one history call the newest messages sent before the backlog boundary, as many as the backlog budget left when the pass started, or
/// one while none is left, and starts the cursor at the highest returned slot dated before the boundary, so the forward reading begins
/// at the boundary and nothing before it is ever fetched again; a slot dated at or after the boundary is left to the forward walk,
/// never handled by the backlog call, and when every returned slot is such a one the cursor starts just below the lowest), mentions of him and replies to him in groups and supergroups by
/// Telegram's mention filter (only such a result can be a reply), never channels, archived chats, Saved Messages, Telegram's service
/// account, his own or service messages; bots like people while the account reads bot messages. A closed flood gate is answered at
/// once, before the session lock and without a connection. Otherwise the account's session lock is taken first; then the account is
/// read again as it is stored (a removal, a renewal or a connection test may have changed it during the wait): gone or disabled ends
/// the read quietly with the cursors unchanged, a flagged or unusable session asks for a new sign-in, a flood gate closed meanwhile is
/// answered without a connection. The stored session read under the lock is the one used (the credential handed over by the chat
/// pass is not, since it may be older); the bot switch and the preview switch are
/// those of the account handed over at read time and of the stored account, both of which must allow them. The text is handed out
/// only when the mode handed over is <see cref="SourceProcessingMode.Distill"/> and the effective mode of the account as it is stored
/// under the lock is Distill as well (the stricter of the two, as the Slack reader decides it; the owner's per-account switch, default
/// notify-only): then a message carries its capped body and its context (see below), otherwise at most the preview, or nothing when the
/// preview is switched off; the mode really used is part of the result (<see cref="ChatFetchResult.ReadMode"/>), and the chat pass
/// decides the AI exclusion of a new reference by it, so a reference read as a preview is always flagged excluded and a reference read
/// as text never is. The end of a list is decided
/// on what Telegram returned, never on what could be mapped: a history walk ends when Telegram returns nothing above the cursor (slots
/// it returned that cannot be mapped are passed over), a mention search is complete when Telegram returned fewer than a page. Each changed private chat
/// is read up to <see cref="TelegramDefaults.MaxNewMessagesPerPass"/> new messages and at most
/// <see cref="TelegramDefaults.MaxHistoryPagesPerChatPerPass"/> history calls (its first read included), so a flood in one chat never
/// keeps the others out; the turn by priority may make at most <see cref="TelegramDefaults.MaxPriorityCallsPerPass"/> calls, checked
/// before every call, so the calls reserved for the chats polled longest ago always stay for them; a group is entered only while all
/// its search calls are left in the current turn, otherwise it is left out without being polled and keeps its place at the front of
/// the turn of the chats polled longest ago; a group's mention search takes at most <see cref="TelegramDefaults.MaxSearchCallsPerGroupPerPass"/> calls, and when that cap
/// (not the time limit, a flood wait or the pass's call cap) ends it before it reached the cursor, the older mentions are given up, so
/// a group never stays blocked and never uses up the calls of the others; a chat is stamped as polled only when its read in this pass
/// ended without being cut (by a failure, the time limit or the calls of the turn; its own page, message or search cap is not a cut),
/// so a cut chat keeps its place at the front of the turn of the chats polled longest ago; the calls are bounded by <see cref="TelegramDefaults.MaxPacedCallsPerPass"/>, which bounds the time the lock is held. A
/// failure is a result: a lost session asks for a new sign-in, a flood wait closes the flood gate and stops the account, a chat that is
/// gone drops its cursor, a cancelled token (the pass's time limit) stops the account; in every case the cursors move only over
/// handled items. After the connection is disposed, a session the library rotated is kept through <see cref="TelegramSessionKeeper"/>
/// (conditional on the secret read under the lock, keeping its authorization id); the handed account is never written to: the result
/// carries the stored secret the read ended with (<see cref="ChatFetchResult.UsedProtectedSecret"/>), so the chat pass flags a lost
/// session against the right secret. The external id is <see cref="TelegramMessageId"/>;
/// the sender address is the sender's peer key; the subject is the chat label; names are cleaned and a numeric id is never a name;
/// the body is the capped text, the preview, or empty, by the mode. The context of a message read as text: for a direct message the
/// <see cref="TelegramDefaults.ContextMessages"/> messages before it in the same chat (one extra history call per chat and pass, only
/// when the pass's own pages do not hold enough; a message the account's references excluded from AI is never one of them), for a
/// group mention or reply the message it replies to (at most <see cref="TelegramDefaults.MaxReplyContextCallsPerGroupPerPass"/> calls
/// per group); every such call is one of the pass's chat calls, so the bounds hold, and a message whose context could not be read is
/// handed out without it. Log lines carry the account id and counts only. A waiting message is read again by
/// <see cref="FetchStoredAsync"/>: under the session lock, on a connection of its own, the chat found in the chat list (the library
/// keeps no access hash between sessions), the message and its context by one history call each; it is gone when the chat or the
/// message is gone, and it is not handed out as text when the account's stored mode is no longer Distill. A reference that was
/// captured as a preview (flagged excluded) is never read again by the pass: it keeps its template note.
/// Read state of chat notes (feature F37, owner decision of 2026-12-10), asked only when the chat pass hands stored notes over (one of
/// the account's step-back switches is on), with no request type beyond the five reading ones (the allow-list is unchanged; nothing is
/// ever marked read): a note is read when its message id is at or below the <c>read_inbox_max_id</c> of its chat, unread otherwise,
/// and only when its chat was on the pinned chats or on a chat list page this session read (the scan stops at the watermark, so a chat
/// further down the list keeps its stored state until it moves up again). A note is answered when the session saw a message of the
/// owner that answers it: in a private chat any later one (the chat's top message when it is his own, or one of the history pages),
/// in a group one that replies to it, looked for after the new messages by at most
/// <see cref="TelegramDefaults.MaxAnsweredChecksPerPass"/> history calls (from the lowest unanswered note of a group whose top message
/// is newer), each one of the pass's chat calls (a failed one is passed over, except a refused session or a flood wait). "Not answered"
/// is never reported. A message captured in such a pass carries its read
/// state and answered flag of the moment. <see cref="CheckReadStatesAsync"/> asks the same for a few notes on the owner's return:
/// under the session lock, on a connection of its own that reads no text (<see cref="NotificationReadMode.None"/>), the account read
/// again as it is stored (gone or disabled: nothing; flagged or without a usable session: a refused sign-in), the chats found among
/// the pinned chats and at most <see cref="TelegramDefaults.MaxRecheckDialogPages"/> chat list pages, at most
/// <see cref="TelegramDefaults.MaxRecheckPeers"/> chats, one history call per unanswered note whose chat has a newer top message; a
/// flood wait closes the flood gate, a lost session is a refused sign-in, every other failure keeps what was found; a session the
/// library rotated is kept.
/// </summary>
/// <param name="connections">Opens the pass connection</param>
/// <param name="sessionLock">One user of the session at a time</param>
/// <param name="floodGate">Skips an account while a flood wait runs</param>
/// <param name="accounts">Reads the account again once the lock is held</param>
/// <param name="credentials">Decrypts the stored secret read under the lock</param>
/// <param name="keeper">Keeps a rotated session</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">Logs counts and kinds</param>
public sealed class TelegramChatReader(
    ITelegramConnectionFactory connections,
    ITelegramSessionLock sessionLock,
    ITelegramFloodGate floodGate,
    ISourceAccountRepository accounts,
    IMailboxCredentialResolver credentials,
    TelegramSessionKeeper keeper,
    IDistillClock clock,
    ILogger<TelegramChatReader> logger) : IChatSourceKindReader, IChatReadStateReader
{
    private const long ChatUid = 0;

    private static readonly IReadOnlySet<string> NoKnownIds = new HashSet<string>(StringComparer.Ordinal);

    public SourceKind Kind => SourceKind.Telegram;

    public async Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null)
    {
        if (!SourceAccountKinds.IsTelegram(account))
        {
            logger.LogWarning("Source account {AccountId} is not a Telegram account; nothing was read", account.Id);
            return LostSession(cursors);
        }

        if (floodGate.ClosedUntil(account.Id, clock.UtcNow) is not null)
        {
            return Stopped(cursors, SourceAccountErrors.TelegramFloodWait);
        }

        IDisposable lease;
        try
        {
            lease = await sessionLock.AcquireAsync(account.Id, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return Stopped(cursors, SourceAccountErrors.TelegramTimeLimit);
        }

        using (lease)
        {
            return await ReadUnderLockAsync(account, mode, cursors, knownExternalIds, aiExcludedExternalIds, readState, cancellationToken);
        }
    }

    public async Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsTelegram(account))
        {
            logger.LogWarning("Source account {AccountId} is not a Telegram account; nothing was read again", account.Id);
            return new ChatStoredFetch(ChatStoredStatus.Failed);
        }

        if (!TelegramMessageId.TryParse(messageRef.ExternalId, out var kind, out var peerId, out var messageId))
        {
            return new ChatStoredFetch(ChatStoredStatus.Gone);
        }

        if (floodGate.ClosedUntil(account.Id, clock.UtcNow) is not null)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        IDisposable lease;
        try
        {
            lease = await sessionLock.AcquireAsync(account.Id, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        using (lease)
        {
            return await ReadStoredUnderLockAsync(
                account, messageRef, TelegramMessageId.PeerKey(kind, peerId), messageId, aiExcludedExternalIds, cancellationToken);
        }
    }

    public async Task<ChatReadStateCheck> CheckReadStatesAsync(
        SourceAccount account, MailboxCredential credential, IReadOnlyList<ChatReadStateCandidate> candidates,
        CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsTelegram(account) || candidates.Count == 0
            || floodGate.ClosedUntil(account.Id, clock.UtcNow) is not null)
        {
            return ChatReadStateCheck.Empty;
        }

        IDisposable lease;
        try
        {
            lease = await sessionLock.AcquireAsync(account.Id, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return ChatReadStateCheck.Empty;
        }

        using (lease)
        {
            return await CheckUnderLockAsync(account, candidates, cancellationToken);
        }
    }

    private async Task<ChatReadStateCheck> CheckUnderLockAsync(
        SourceAccount account, IReadOnlyList<ChatReadStateCandidate> candidates, CancellationToken cancellationToken)
    {
        SourceAccount? stored;
        MailboxCredentialResolution resolution;
        try
        {
            stored = await accounts.FindAsync(account.Id, cancellationToken);
            if (stored is null || !stored.IsEnabled || !SourceAccountKinds.IsTelegram(stored))
            {
                return ChatReadStateCheck.Empty;
            }

            if (stored.NeedsSignIn)
            {
                return ChatReadStateCheck.RefusedSignIn;
            }

            resolution = await credentials.ResolveAsync(stored, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return ChatReadStateCheck.Empty;
        }

        if (resolution.Credential is not { } credential
            || !TelegramStoredSecret.TryParse(credential.Secret, out var secret)
            || !long.TryParse(stored.ExternalUserId, NumberStyles.None, CultureInfo.InvariantCulture, out var selfUserId)
            || selfUserId <= 0
            || stored.TelegramApiId is not { } apiId
            || apiId <= 0)
        {
            return ChatReadStateCheck.RefusedSignIn;
        }

        if (floodGate.ClosedUntil(account.Id, clock.UtcNow) is not null)
        {
            return ChatReadStateCheck.Empty;
        }

        var includeBots = account.IncludeBotMessages && stored.IncludeBotMessages;
        var pass = new TelegramPass(account.Id, selfUserId, includeBots, false, NoKnownIds, account, [], NoKnownIds, clock.UtcNow);
        var peers = Parsed(candidates).Select(note => note.PeerKey).Distinct(StringComparer.Ordinal)
            .Take(TelegramDefaults.MaxRecheckPeers).ToHashSet(StringComparer.Ordinal);
        var checkedNotes = Parsed(candidates).Where(note => peers.Contains(note.PeerKey)).Select(note => note.Candidate).ToList();
        var connection = connections.Create(new TelegramConnectionRequest(
            account.Id, apiId, secret.ApiHash, secret.Session, TelegramConnectionPurpose.Pass, NotificationReadMode.None, selfUserId));
        try
        {
            await connection.ConnectAsync(cancellationToken);
            await FindChatsAsync(pass, connection, checkedNotes, cancellationToken);
            foreach (var (_, peerKey, _, messageId) in Unanswered(pass, checkedNotes).ToList())
            {
                if (pass.ChatOf(peerKey) is { } entry && entry.Dialog.TopMessageId > messageId)
                {
                    await LookForOwnRepliesAsync(pass, connection, entry, messageId, cancellationToken);
                }
            }
        }
        catch (TelegramCallException exception) when (exception.Kind == TelegramErrorKind.SignInRequired)
        {
            logger.LogWarning("Telegram source account {AccountId} needs a new sign-in", account.Id);
            return ChatReadStateCheck.RefusedSignIn;
        }
        catch (TelegramCallException exception)
        {
            if (exception.Kind == TelegramErrorKind.FloodWait)
            {
                floodGate.Close(account.Id, clock.UtcNow.AddSeconds(exception.RetryAfterSeconds ?? TelegramDefaults.DefaultFloodWaitSeconds));
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            await connection.DisposeAsync();
            await keeper.SaveAsync(stored, secret, connection.LatestSession);
        }

        var check = ReadStatesOf(pass, checkedNotes);
        logger.LogInformation(
            "Telegram source account {AccountId}: {Checked} notes rechecked, {Known} read states known, {Answered} answered",
            account.Id, checkedNotes.Count, check.ReadStates.Count, check.Answered.Count);
        return check;
    }

    /// <summary>
    /// Finds the chats of the listed notes on the chat list: the pinned chats, then at most
    /// <see cref="TelegramDefaults.MaxRecheckDialogPages"/> pages, until every chat was seen or the list ends.
    /// </summary>
    private static async Task FindChatsAsync(
        TelegramPass pass, ITelegramConnection connection, IReadOnlyList<ChatReadStateCandidate> candidates, CancellationToken cancellationToken)
    {
        var wanted = Parsed(candidates).Select(note => note.PeerKey).ToHashSet(StringComparer.Ordinal);
        pass.AddDialogs(await connection.GetPinnedDialogsAsync(cancellationToken));
        TelegramDialogOffset? offset = null;
        for (var page = 0; page < TelegramDefaults.MaxRecheckDialogPages && wanted.Any(key => pass.ChatOf(key) is null); page++)
        {
            var dialogs = await connection.GetDialogsAsync(offset, cancellationToken);
            pass.AddDialogs(dialogs);
            if (dialogs.ReachedEnd || dialogs.Next is not { } next)
            {
                return;
            }

            offset = next;
        }
    }

    private async Task<ChatStoredFetch> ReadStoredUnderLockAsync(
        SourceAccount account, MessageRef messageRef, string peerKey, int messageId, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken)
    {
        SourceAccount? stored;
        MailboxCredentialResolution resolution;
        try
        {
            stored = await accounts.FindAsync(account.Id, cancellationToken);
            if (stored is null || !stored.IsEnabled || !SourceAccountKinds.IsTelegram(stored))
            {
                return new ChatStoredFetch(ChatStoredStatus.Unavailable);
            }

            if (stored.NeedsSignIn)
            {
                return new ChatStoredFetch(ChatStoredStatus.SignInRequired);
            }

            resolution = await credentials.ResolveAsync(stored, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        if (resolution.Credential is not { } credential
            || !TelegramStoredSecret.TryParse(credential.Secret, out var secret)
            || !long.TryParse(stored.ExternalUserId, NumberStyles.None, CultureInfo.InvariantCulture, out var selfUserId)
            || selfUserId <= 0
            || stored.TelegramApiId is not { } apiId
            || apiId <= 0)
        {
            return new ChatStoredFetch(ChatStoredStatus.SignInRequired);
        }

        if (floodGate.ClosedUntil(account.Id, clock.UtcNow) is not null)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        var allowsText = AllowsText(SourceProcessingMode.Distill, account, stored);
        if (!messageRef.ExcludedFromAi && !allowsText)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        var distill = allowsText && !messageRef.ExcludedFromAi;
        var includeBots = account.IncludeBotMessages && stored.IncludeBotMessages;
        var pass = new TelegramPass(
            account.Id, selfUserId, includeBots, distill, aiExcludedExternalIds, account, [], NoKnownIds, clock.UtcNow);
        var connection = connections.Create(new TelegramConnectionRequest(
            account.Id, apiId, secret.ApiHash, secret.Session, TelegramConnectionPurpose.Pass, ReadModeOf(distill, account, stored), selfUserId));
        try
        {
            await connection.ConnectAsync(cancellationToken);
            return await ReadStoredMessageAsync(pass, connection, messageRef, peerKey, messageId, cancellationToken);
        }
        catch (TelegramCallException exception)
        {
            return StoredFailure(account.Id, exception);
        }
        catch (OperationCanceledException)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }
        finally
        {
            await connection.DisposeAsync();
            await keeper.SaveAsync(stored, secret, connection.LatestSession);
        }
    }

    private async Task<ChatStoredFetch> ReadStoredMessageAsync(
        TelegramPass pass, ITelegramConnection connection, MessageRef messageRef, string peerKey, int messageId,
        CancellationToken cancellationToken)
    {
        if (await FindPeerAsync(pass, connection, peerKey, messageRef.ReceivedUtc, cancellationToken) is not { } peer)
        {
            return new ChatStoredFetch(ChatStoredStatus.Failed);
        }

        var direct = peer.Kind == TelegramPeerKind.User;
        var limit = direct && pass.WithText ? 1 + TelegramDefaults.ContextMessages : 1;
        var page = await connection.GetHistoryUpToAsync(peer, messageId, limit, cancellationToken);
        pass.AddUsers(page.Users);
        if (page.Messages.FirstOrDefault(message => message.Id == messageId) is not { SenderUserId: > 0 } target || target.IsService)
        {
            return new ChatStoredFetch(ChatStoredStatus.Gone);
        }

        IReadOnlyList<ChatContextLine>? context = null;
        if (pass.WithText && direct)
        {
            context = TelegramContext.Earlier(pass, peerKey, page.Messages, messageId);
        }
        else if (pass.WithText && target.ReplyToId is { } repliedId)
        {
            var replied = await connection.GetHistoryUpToAsync(peer, repliedId, 1, cancellationToken);
            pass.AddUsers(replied.Users);
            context = TelegramContext.Replied(pass, peerKey, replied.Messages.FirstOrDefault(message => message.Id == repliedId));
        }

        var sender = target.SenderUserId!.Value;
        var user = pass.Users.GetValueOrDefault(sender);
        var name = TelegramPass.CleanName(user?.Name);
        var chatContext = messageRef.ChatContext ?? (direct ? ChatContext.DirectMessage : ChatContext.Mention);
        var candidate = new TelegramCandidate(
            messageRef.ExternalId, peerKey, messageId, target.DateUtc, sender, name.Length > 0 || !direct ? name : messageRef.Subject,
            messageRef.Subject, chatContext, target.Text, target.ContentLabel, user?.IsBot == true, context);
        return new ChatStoredFetch(ChatStoredStatus.Found, ToMessage(candidate, isBacklog: false));
    }

    private static async Task<TelegramPeer?> FindPeerAsync(
        TelegramPass pass, ITelegramConnection connection, string peerKey, DateTime sentUtc, CancellationToken cancellationToken)
    {
        var pinned = await connection.GetPinnedDialogsAsync(cancellationToken);
        pass.AddUsers(pinned.Users);
        if (PeerOf(pinned, peerKey) is { } pinnedPeer)
        {
            return pinnedPeer;
        }

        TelegramDialogOffset? offset = null;
        for (var index = 0; index < TelegramDefaults.MaxDialogPages; index++)
        {
            var dialogs = await connection.GetDialogsAsync(offset, cancellationToken);
            pass.AddUsers(dialogs.Users);
            if (PeerOf(dialogs, peerKey) is { } peer)
            {
                return peer;
            }

            if (dialogs.ReachedEnd || dialogs.Next is not { } next || (next.DateUtc != DateTime.MinValue && next.DateUtc < sentUtc))
            {
                return null;
            }

            offset = next;
        }

        return null;
    }

    private static TelegramPeer? PeerOf(TelegramDialogPage page, string peerKey) =>
        page.Dialogs.Select(dialog => dialog.Peer)
            .FirstOrDefault(peer => peer.Kind != TelegramPeerKind.Channel && peer.Id > 0 && peer.Key == peerKey);

    private ChatStoredFetch StoredFailure(Guid accountId, TelegramCallException exception)
    {
        switch (exception.Kind)
        {
            case TelegramErrorKind.PeerGone:
                return new ChatStoredFetch(ChatStoredStatus.Gone);
            case TelegramErrorKind.SignInRequired:
                return new ChatStoredFetch(ChatStoredStatus.SignInRequired);
            case TelegramErrorKind.FloodWait:
                floodGate.Close(accountId, clock.UtcNow.AddSeconds(exception.RetryAfterSeconds ?? TelegramDefaults.DefaultFloodWaitSeconds));
                return new ChatStoredFetch(ChatStoredStatus.Unavailable);
            case TelegramErrorKind.Unreachable:
                return new ChatStoredFetch(ChatStoredStatus.Unavailable);
            default:
                return new ChatStoredFetch(ChatStoredStatus.Failed);
        }
    }

    private static bool AllowsText(SourceProcessingMode mode, SourceAccount account, SourceAccount stored) =>
        mode == SourceProcessingMode.Distill
        && SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode) == SourceProcessingMode.Distill
        && SourceProcessingRules.EffectiveMode(stored.Kind, stored.ProcessingMode) == SourceProcessingMode.Distill;

    private static NotificationReadMode ReadModeOf(bool distill, SourceAccount account, SourceAccount stored) =>
        distill ? NotificationReadMode.Text
        : account.NotifyPreviewEnabled && stored.NotifyPreviewEnabled ? NotificationReadMode.Preview
        : NotificationReadMode.None;

    private async Task<ChatFetchResult> ReadUnderLockAsync(
        SourceAccount account, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors, IReadOnlySet<string> knownExternalIds,
        IReadOnlySet<string> aiExcludedExternalIds, IReadOnlyList<ChatReadStateCandidate>? readState, CancellationToken cancellationToken)
    {
        SourceAccount? stored;
        MailboxCredentialResolution resolution;
        try
        {
            stored = await accounts.FindAsync(account.Id, cancellationToken);
            if (stored is null || !stored.IsEnabled || !SourceAccountKinds.IsTelegram(stored))
            {
                logger.LogInformation("Telegram source account {AccountId} was removed or disabled while its pass waited; nothing was read", account.Id);
                return Stopped(cursors, null);
            }

            if (stored.NeedsSignIn)
            {
                return LostSession(cursors, stored.ProtectedSecret);
            }

            resolution = await credentials.ResolveAsync(stored, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return Stopped(cursors, SourceAccountErrors.TelegramTimeLimit);
        }

        if (resolution.Credential is not { } credential
            || !TelegramStoredSecret.TryParse(credential.Secret, out var secret)
            || !long.TryParse(stored.ExternalUserId, NumberStyles.None, CultureInfo.InvariantCulture, out var selfUserId)
            || selfUserId <= 0
            || stored.TelegramApiId is not { } apiId
            || apiId <= 0)
        {
            logger.LogWarning("Telegram source account {AccountId} has no usable session; nothing was read", account.Id);
            return LostSession(cursors, stored.ProtectedSecret);
        }

        if (floodGate.ClosedUntil(account.Id, clock.UtcNow) is not null)
        {
            return Stopped(cursors, SourceAccountErrors.TelegramFloodWait);
        }

        var includeBots = account.IncludeBotMessages && stored.IncludeBotMessages;
        var distill = AllowsText(mode, account, stored);
        var pass = new TelegramPass(
            account.Id, selfUserId, includeBots, distill, aiExcludedExternalIds, account, cursors, knownExternalIds, clock.UtcNow);
        var connection = connections.Create(new TelegramConnectionRequest(
            account.Id, apiId, secret.ApiHash, secret.Session, TelegramConnectionPurpose.Pass, ReadModeOf(distill, account, stored), selfUserId));
        var usedSecret = stored.ProtectedSecret;
        try
        {
            await connection.ConnectAsync(cancellationToken);
            await ScanAsync(pass, connection, cancellationToken);
            await ReadChangedAsync(pass, connection, cancellationToken);
            if (readState is not null)
            {
                await CheckGroupAnswersAsync(pass, connection, readState, cancellationToken);
            }
        }
        catch (TelegramCallException exception)
        {
            pass.Accept(exception, null);
        }
        catch (OperationCanceledException)
        {
            pass.StopForTimeLimit();
        }
        finally
        {
            await connection.DisposeAsync();
            usedSecret = await keeper.SaveAsync(stored, secret, connection.LatestSession) ?? usedSecret;
        }

        if (pass.FloodWaitSeconds is { } wait)
        {
            floodGate.Close(account.Id, clock.UtcNow.AddSeconds(wait));
        }

        if (pass.SignInRequired)
        {
            logger.LogWarning("Telegram source account {AccountId} needs a new sign-in", account.Id);
            return LostSession(cursors, usedSecret);
        }

        var (selected, skippedBacklog) = pass.Select();
        pass.UpdateWatermark();
        if (pass.GivenUpMentions > 0)
        {
            logger.LogWarning(
                "Telegram source account {AccountId}: at most {GivenUp} older mentions given up in groups with more piled up than one pass searches",
                account.Id, pass.GivenUpMentions);
        }

        logger.LogInformation(
            "Telegram source account {AccountId}: {Captured} captured, {Skipped} skipped by rule, {SkippedBacklog} backlog beyond the budget, {Calls} chat calls",
            account.Id, selected.Count, pass.SkippedByRule, skippedBacklog, pass.PeerCalls);
        return new ChatFetchResult(
            selected.Select(candidate => WithCaptureState(pass, candidate, ToMessage(candidate, pass.IsBacklog(candidate.DateUtc)), readState))
                .ToList(),
            pass.Cursors(),
            pass.LastError,
            false,
            skippedBacklog,
            pass.BacklogWalked(),
            usedSecret,
            distill ? SourceProcessingMode.Distill : SourceProcessingMode.NotifyOnly,
            readState is null ? null : ReadStatesOf(pass, readState));
    }

    private static ChatFetchResult LostSession(IReadOnlyList<ChatCursor> cursors, string? usedSecret = null) =>
        new([], cursors, SourceAccountErrors.SignInRequired, true, 0, UsedProtectedSecret: usedSecret);

    private static ChatFetchResult Stopped(IReadOnlyList<ChatCursor> cursors, string? error) => new([], cursors, error, false, 0);

    private static async Task ScanAsync(TelegramPass pass, ITelegramConnection connection, CancellationToken cancellationToken)
    {
        pass.AddDialogs(await connection.GetPinnedDialogsAsync(cancellationToken));
        TelegramDialogOffset? offset = null;
        for (var page = 0; page < TelegramDefaults.MaxDialogPages; page++)
        {
            var dialogs = await connection.GetDialogsAsync(offset, cancellationToken);
            pass.AddDialogs(dialogs);
            if (dialogs.ReachedEnd)
            {
                pass.CompleteScan();
                return;
            }

            if (dialogs.Next is not { } next)
            {
                pass.ScanIncomplete();
                return;
            }

            if (pass.ScanStopsBefore(next))
            {
                pass.CompleteScan();
                return;
            }

            offset = next;
        }
    }

    private static async Task ReadChangedAsync(TelegramPass pass, ITelegramConnection connection, CancellationToken cancellationToken)
    {
        var read = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in pass.ChangedByPriority())
        {
            if (pass.Stopped || pass.PeerCalls >= TelegramDefaults.MaxPriorityCallsPerPass)
            {
                break;
            }

            if (!pass.HasCallsFor(entry, TelegramDefaults.MaxPriorityCallsPerPass))
            {
                continue;
            }

            read.Add(entry.Key);
            await ReadChatAsync(pass, connection, entry, TelegramDefaults.MaxPriorityCallsPerPass, cancellationToken);
        }

        foreach (var entry in pass.ChangedByOldestPoll().Where(entry => !read.Contains(entry.Key)))
        {
            if (pass.Stopped || pass.PeerCalls >= TelegramDefaults.MaxPeerCallsPerPass)
            {
                break;
            }

            if (!pass.HasCallsFor(entry, TelegramDefaults.MaxPeerCallsPerPass))
            {
                continue;
            }

            await ReadChatAsync(pass, connection, entry, TelegramDefaults.MaxPeerCallsPerPass, cancellationToken);
        }
    }

    private static async Task ReadChatAsync(
        TelegramPass pass, ITelegramConnection connection, TelegramChatEntry entry, int callLimit, CancellationToken cancellationToken)
    {
        try
        {
            if (entry.Dialog.Peer.Kind == TelegramPeerKind.User)
            {
                await ReadPrivateAsync(pass, connection, entry, callLimit, cancellationToken);
            }
            else
            {
                await ReadGroupAsync(pass, connection, entry, callLimit, cancellationToken);
            }
        }
        catch (TelegramCallException exception) when (exception.Kind == TelegramErrorKind.PeerGone)
        {
            pass.Accept(exception, entry.Key);
        }
    }

    private static async Task ReadPrivateAsync(
        TelegramPass pass, ITelegramConnection connection, TelegramChatEntry entry, int callLimit, CancellationToken cancellationToken)
    {
        var seen = new List<TelegramMessageInfo>();
        await ReadPrivatePagesAsync(pass, connection, entry, callLimit, seen, cancellationToken);
        await AttachDirectContextAsync(pass, connection, entry, seen, callLimit, cancellationToken);
    }

    private static async Task AttachDirectContextAsync(
        TelegramPass pass, ITelegramConnection connection, TelegramChatEntry entry, List<TelegramMessageInfo> seen, int callLimit,
        CancellationToken cancellationToken)
    {
        if (!pass.WithText || pass.NewCandidatesOf(entry.Key) is not { Count: > 0 } fresh)
        {
            return;
        }

        var lowest = fresh.Min(candidate => candidate.MessageId);
        if (lowest > 1 && !TelegramContext.HasEnoughBefore(pass, entry.Key, seen, lowest) && pass.TryCall(callLimit))
        {
            var before = await connection.GetHistoryUpToAsync(entry.Dialog.Peer, lowest - 1, TelegramDefaults.ContextMessages, cancellationToken);
            pass.AddUsers(before.Users);
            seen.AddRange(before.Messages);
        }

        foreach (var candidate in fresh)
        {
            pass.SetContext(candidate.ExternalId, TelegramContext.Earlier(pass, entry.Key, seen, candidate.MessageId));
        }
    }

    private static async Task ReadPrivatePagesAsync(
        TelegramPass pass, ITelegramConnection connection, TelegramChatEntry entry, int callLimit, List<TelegramMessageInfo> seen,
        CancellationToken cancellationToken)
    {
        var dialog = entry.Dialog;
        var cursor = pass.CursorOf(entry.Key);
        var pages = 0;
        if (cursor is null)
        {
            if (!pass.TryCall(callLimit))
            {
                return;
            }

            pages++;
            var backlog = await connection.GetHistoryBeforeAsync(dialog.Peer, pass.FirstReadBeforeUtc, pass.BacklogFetchLimit, cancellationToken);
            pass.AddUsers(backlog.Users);
            seen.AddRange(backlog.Messages);
            cursor = pass.CreateCursor(entry.Key, entry.Label, FirstReadCursorOf(backlog, pass.FirstReadBeforeUtc));
            foreach (var message in backlog.Messages.Where(message => pass.IsBacklog(message.DateUtc)))
            {
                Handle(pass, cursor, entry, message, ChatContext.DirectMessage);
            }
        }

        var after = TelegramPass.LastIdOf(cursor);
        while (after < dialog.TopMessageId && !pass.ChatCapReached(entry.Key) && pages < TelegramDefaults.MaxHistoryPagesPerChatPerPass)
        {
            if (!pass.TryCall(callLimit))
            {
                return;
            }

            pages++;
            var page = await connection.GetHistoryAfterAsync(dialog.Peer, after, cancellationToken);
            pass.AddUsers(page.Users);
            seen.AddRange(page.Messages);
            if (page.HighestReturnedId <= after)
            {
                pass.Skip(cursor, dialog.TopMessageId, dialog.TopMessageUtc);
                break;
            }

            foreach (var message in page.Messages.OrderBy(message => message.Id))
            {
                Handle(pass, cursor, entry, message, ChatContext.DirectMessage);
            }

            pass.PassOver(cursor, page.HighestReturnedId);
            after = page.HighestReturnedId;
        }

        cursor.LastPolledUtc = pass.NowUtc;
    }

    /// <summary>
    /// The first-read cursor: the highest returned slot dated before <paramref name="firstReadBeforeUtc"/>
    /// (<see cref="TelegramPass.FirstReadBeforeUtc"/>: the boundary, or the retention floor when that is later); when Telegram returned
    /// slots but none of them is dated before it (only later slots or slots without a date), just below the lowest returned one, so the
    /// forward walk starts there and never crawls the history from its start.
    /// </summary>
    private static int FirstReadCursorOf(TelegramMessagePage backlog, DateTime firstReadBeforeUtc)
    {
        var dated = backlog.HighestIdDatedBefore(firstReadBeforeUtc);
        return dated == 0 && backlog.ReturnedCount > 0 && backlog.LowestReturnedId > 0 ? backlog.LowestReturnedId - 1 : dated;
    }

    private static async Task ReadGroupAsync(
        TelegramPass pass, ITelegramConnection connection, TelegramChatEntry entry, int callLimit, CancellationToken cancellationToken)
    {
        var dialog = entry.Dialog;
        var cursor = pass.CursorOf(entry.Key) ?? pass.CreateCursor(entry.Key, entry.Label, null);
        var since = cursor.LastTs is null ? pass.WindowStartUtc : (DateTime?)null;
        var afterId = TelegramPass.LastIdOf(cursor);
        var found = new List<TelegramMessageInfo>();
        var below = 0;
        var complete = false;
        var searches = 0;
        var totalCount = 0;
        while (searches < TelegramDefaults.MaxSearchCallsPerGroupPerPass && pass.TryCall(callLimit))
        {
            searches++;
            var page = await connection.SearchMentionsAsync(dialog.Peer, afterId, below, since, cancellationToken);
            pass.AddUsers(page.Users);
            found.AddRange(page.Messages);
            totalCount = page.TotalCount;
            if (page.ReturnedCount < TelegramDefaults.HistoryPageSize)
            {
                complete = true;
                break;
            }

            below = page.LowestReturnedId;
        }

        if (!complete && searches == TelegramDefaults.MaxSearchCallsPerGroupPerPass)
        {
            pass.GiveUpBelow(cursor, below, totalCount - found.DistinctBy(message => message.Id).Count());
        }
        else if (!complete)
        {
            pass.Block(cursor);
        }

        var contextCalls = 0;
        foreach (var message in found.Where(message => message.Id > afterId).DistinctBy(message => message.Id).OrderBy(message => message.Id))
        {
            var candidate = Handle(pass, cursor, entry, message, message.MentionsSelf || !message.IsReply ? ChatContext.Mention : ChatContext.Reply);
            if (candidate is not null && pass.WithText && message.ReplyToId is { } repliedId && !pass.Known.Contains(candidate.ExternalId)
                && contextCalls < TelegramDefaults.MaxReplyContextCallsPerGroupPerPass && pass.TryCall(callLimit))
            {
                contextCalls++;
                var replied = await connection.GetHistoryUpToAsync(dialog.Peer, repliedId, 1, cancellationToken);
                pass.AddUsers(replied.Users);
                pass.SetContext(
                    candidate.ExternalId,
                    TelegramContext.Replied(pass, entry.Key, replied.Messages.FirstOrDefault(reply => reply.Id == repliedId)));
            }
        }

        if (complete)
        {
            pass.Skip(cursor, dialog.TopMessageId, dialog.TopMessageUtc);
        }

        if (complete || searches == TelegramDefaults.MaxSearchCallsPerGroupPerPass)
        {
            cursor.LastPolledUtc = pass.NowUtc;
        }
    }

    private static TelegramCandidate? Handle(
        TelegramPass pass, ChatCursor cursor, TelegramChatEntry entry, TelegramMessageInfo message, ChatContext context)
    {
        pass.NoteOutgoing(entry.Key, message);
        if (pass.BeforeWindow(message.DateUtc) || message.Outgoing || message.IsService
            || message.SenderUserId is not { } sender || sender <= 0 || sender == pass.SelfUserId)
        {
            pass.Skip(cursor, message.Id, message.DateUtc);
            return null;
        }

        var user = pass.Users.GetValueOrDefault(sender);
        var isBot = user?.IsBot == true;
        if (isBot && !pass.IncludeBots)
        {
            pass.Skip(cursor, message.Id, message.DateUtc);
            return null;
        }

        var name = TelegramPass.CleanName(user?.Name);
        var senderName = name.Length > 0 || context != ChatContext.DirectMessage ? name : entry.Label;
        var candidate = new TelegramCandidate(
            TelegramMessageId.Build(entry.Key, message.Id), entry.Key, message.Id, message.DateUtc, sender, senderName, entry.Label,
            context, message.Text, message.ContentLabel, isBot);
        pass.AddCandidate(cursor, candidate);
        return candidate;
    }

    /// <summary>
    /// After the new messages, looks for the owner's replies in groups (feature F37): for at most
    /// <see cref="TelegramDefaults.MaxAnsweredChecksPerPass"/> groups that hold an unanswered note and a newer top message than it, one
    /// history call from the lowest such note on, each one of the pass's chat calls. A failed call is passed over and never fails the
    /// read; only a refused session or a flood wait stops the account as in the read (they concern every later call), and the pass's
    /// time limit ends it as it ends the read.
    /// </summary>
    private static async Task CheckGroupAnswersAsync(
        TelegramPass pass, ITelegramConnection connection, IReadOnlyList<ChatReadStateCandidate> candidates, CancellationToken cancellationToken)
    {
        var groups = Unanswered(pass, candidates)
            .Where(note => !note.Private)
            .GroupBy(note => note.PeerKey, StringComparer.Ordinal)
            .Select(group => (Entry: pass.ChatOf(group.Key), LowestId: group.Min(note => note.MessageId)))
            .Where(group => group.Entry is { } chat && chat.Dialog.TopMessageId > group.LowestId)
            .Take(TelegramDefaults.MaxAnsweredChecksPerPass)
            .ToList();
        foreach (var (entry, lowestId) in groups)
        {
            if (pass.Stopped || !pass.TryCall(TelegramDefaults.MaxPeerCallsPerPass))
            {
                return;
            }

            await LookForOwnRepliesAsync(pass, connection, entry!, lowestId, cancellationToken);
        }
    }

    private static async Task LookForOwnRepliesAsync(
        TelegramPass pass, ITelegramConnection connection, TelegramChatEntry entry, int afterId, CancellationToken cancellationToken)
    {
        try
        {
            var page = await connection.GetHistoryAfterAsync(entry.Dialog.Peer, afterId, cancellationToken);
            foreach (var message in page.Messages)
            {
                pass.NoteOutgoing(entry.Key, message);
            }
        }
        catch (TelegramCallException exception)
            when (exception.Kind is not (TelegramErrorKind.SignInRequired or TelegramErrorKind.FloodWait))
        {
        }
    }

    private static IEnumerable<(ChatReadStateCandidate Candidate, string PeerKey, bool Private, int MessageId)> Parsed(
        IReadOnlyList<ChatReadStateCandidate> candidates)
    {
        foreach (var candidate in candidates)
        {
            if (TelegramMessageId.TryParse(candidate.ExternalId, out var kind, out var peerId, out var messageId))
            {
                yield return (candidate, TelegramMessageId.PeerKey(kind, peerId), kind == TelegramPeerKind.User, messageId);
            }
        }
    }

    private static IEnumerable<(ChatReadStateCandidate Candidate, string PeerKey, bool Private, int MessageId)> Unanswered(
        TelegramPass pass, IReadOnlyList<ChatReadStateCandidate> candidates) =>
        Parsed(candidates).Where(note => !note.Candidate.SourceAnswered && !pass.IsAnswered(note.PeerKey, note.Private, note.MessageId));

    /// <summary>
    /// What this session saw about the listed notes (feature F37): read or unread for a note whose chat was on the scanned chat list,
    /// answered for a note the owner's own messages answer. A note whose chat was not seen gets no read state.
    /// </summary>
    private static ChatReadStateCheck ReadStatesOf(TelegramPass pass, IReadOnlyList<ChatReadStateCandidate> candidates)
    {
        var states = new Dictionary<string, SourceReadState>(StringComparer.Ordinal);
        var answered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (candidate, peerKey, privateChat, messageId) in Parsed(candidates))
        {
            if (pass.ReadStateOf(peerKey, messageId) is { } state)
            {
                states[candidate.ExternalId] = state;
            }

            if (!candidate.SourceAnswered && pass.IsAnswered(peerKey, privateChat, messageId))
            {
                answered.Add(candidate.ExternalId);
            }
        }

        return new ChatReadStateCheck(states, answered);
    }

    private static SourceMessage WithCaptureState(
        TelegramPass pass, TelegramCandidate candidate, SourceMessage message, IReadOnlyList<ChatReadStateCandidate>? readState)
    {
        if (readState is null)
        {
            return message;
        }

        var privateChat = candidate.Context == ChatContext.DirectMessage;
        return message with
        {
            ReadStateAtCapture = pass.ReadStateOf(candidate.PeerKey, candidate.MessageId) ?? SourceReadState.Unknown,
            AnsweredAtCapture = pass.IsAnswered(candidate.PeerKey, privateChat, candidate.MessageId),
        };
    }

    private static SourceMessage ToMessage(TelegramCandidate candidate, bool isBacklog) =>
        new(
            ChatUid,
            candidate.ExternalId,
            candidate.SenderName,
            TelegramMessageId.PeerKey(TelegramPeerKind.User, candidate.SenderUserId),
            candidate.ChatLabel,
            candidate.DateUtc,
            candidate.Text,
            false,
            MessagePlatform.Telegram,
            candidate.Context,
            candidate.ContextLines,
            ContentLabel: candidate.ContentLabel,
            IsChatBacklog: isBacklog,
            IsFromBot: candidate.IsFromBot);
}
