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
/// Reads what is addressed to the owner in one Telegram account, read-only and only without AI (owner decisions 1 to 4; reading steps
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
/// those of the account handed over at read time and of the stored account, both of which must allow them. The end of a list is decided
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
/// the body is at most the preview, or empty. Log lines carry the account id and counts only. A stored message is never read again:
/// Telegram references are excluded from AI and get their template note without the source (<see cref="FetchStoredAsync"/> is
/// unreachable and throws).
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
    ILogger<TelegramChatReader> logger) : IChatSourceReader
{
    private const long ChatUid = 0;

    public async Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken)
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
            return await ReadUnderLockAsync(account, mode, cursors, knownExternalIds, cancellationToken);
        }
    }

    public Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken) =>
        throw new InvalidOperationException("A Telegram message is never read again: every Telegram reference is excluded from AI.");

    private async Task<ChatFetchResult> ReadUnderLockAsync(
        SourceAccount account, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors, IReadOnlySet<string> knownExternalIds,
        CancellationToken cancellationToken)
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
        var withPreview = mode == SourceProcessingMode.NotifyOnly && account.NotifyPreviewEnabled && stored.NotifyPreviewEnabled;
        var pass = new TelegramPass(account.Id, selfUserId, includeBots, account, cursors, knownExternalIds, clock.UtcNow);
        var connection = connections.Create(new TelegramConnectionRequest(
            account.Id, apiId, secret.ApiHash, secret.Session, TelegramConnectionPurpose.Pass, withPreview, selfUserId));
        var usedSecret = stored.ProtectedSecret;
        try
        {
            await connection.ConnectAsync(cancellationToken);
            await ScanAsync(pass, connection, cancellationToken);
            await ReadChangedAsync(pass, connection, cancellationToken);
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
            selected.Select(candidate => ToMessage(candidate, pass)).ToList(),
            pass.Cursors(),
            pass.LastError,
            false,
            skippedBacklog,
            pass.BacklogWalked(),
            usedSecret);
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

        foreach (var message in found.Where(message => message.Id > afterId).DistinctBy(message => message.Id).OrderBy(message => message.Id))
        {
            Handle(pass, cursor, entry, message, message.MentionsSelf || !message.IsReply ? ChatContext.Mention : ChatContext.Reply);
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

    private static void Handle(TelegramPass pass, ChatCursor cursor, TelegramChatEntry entry, TelegramMessageInfo message, ChatContext context)
    {
        if (pass.BeforeWindow(message.DateUtc) || message.Outgoing || message.IsService
            || message.SenderUserId is not { } sender || sender <= 0 || sender == pass.SelfUserId)
        {
            pass.Skip(cursor, message.Id, message.DateUtc);
            return;
        }

        var user = pass.Users.GetValueOrDefault(sender);
        var isBot = user?.IsBot == true;
        if (isBot && !pass.IncludeBots)
        {
            pass.Skip(cursor, message.Id, message.DateUtc);
            return;
        }

        var name = TelegramPass.CleanName(user?.Name);
        var senderName = name.Length > 0 || context != ChatContext.DirectMessage ? name : entry.Label;
        pass.AddCandidate(cursor, new TelegramCandidate(
            TelegramMessageId.Build(entry.Key, message.Id), entry.Key, message.Id, message.DateUtc, sender, senderName, entry.Label,
            context, message.Preview, message.ContentLabel, isBot));
    }

    private static SourceMessage ToMessage(TelegramCandidate candidate, TelegramPass pass) =>
        new(
            ChatUid,
            candidate.ExternalId,
            candidate.SenderName,
            TelegramMessageId.PeerKey(TelegramPeerKind.User, candidate.SenderUserId),
            candidate.ChatLabel,
            candidate.DateUtc,
            candidate.Preview,
            false,
            MessagePlatform.Telegram,
            candidate.Context,
            ContentLabel: candidate.ContentLabel,
            IsChatBacklog: pass.IsBacklog(candidate.DateUtc),
            IsFromBot: candidate.IsFromBot);
}
