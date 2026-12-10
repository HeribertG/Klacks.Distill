// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Reads what is addressed to the owner in one Slack account (design section 3.3), read-only. A: his DMs and group DMs
/// (<c>users.conversations</c>, then <c>conversations.history</c> per conversation from its cursor, at most 60 calls per pass, 15 of
/// them for the longest unpolled ones; a DM thread parent registers a thread). B: mentions of him by one windowed
/// <c>search.messages</c> (at most 3 pages), each new match read with <c>conversations.replies</c> for context and to register its
/// thread, at most <see cref="SlackDefaults.MaxMentionRepliesCallsPerPass"/> per pass: those after the account's backlog boundary
/// first, oldest first, then those of the backlog, newest first; a match beyond the cap (or after a stop, also the one whose read the time limit cancelled) is deferred, so the mention cursor stays in front of it and a later pass
/// reads it (already captured ones are skipped there without a call). C: his own recent messages by search (only those past the search cursor) register the threads he writes in, and a top-level
/// channel post of his for one day after he posted it (at most 20 replies calls per pass). D: every followed thread (window 7 days from
/// his last message or mention, one day for his own post, at most 40 per pass, round robin) gives its new replies. E: names from
/// <c>users.info</c>, cached (every answer with its <c>is_bot</c>, also one whose name is empty or is blanked by the bot name rule, so
/// such a user is not asked again within the cache's lifetime), without control or format characters and capped, at most
/// <see cref="SlackDefaults.MaxNameLookupsPerPass"/> calls per account and pass (new messages and re-reads together; beyond that a
/// name stays empty until a later pass finds it in the cache); a name that cannot be resolved (rate limit, refused
/// lookup) stays empty, never the raw user id (the id travels only as the sender address), and a DM keeps its stored label. A
/// conversation label that cannot be resolved (a DM partner without a name, a channel without a name) is empty, never a raw id; a
/// group message leaves the reader without a label (the pass stores the group label of the note language). A message from a bot or an
/// app (it carries a <c>bot_id</c> or the subtype <c>bot_message</c>) is read by the same rules as one from a person while the account's
/// <see cref="SourceAccount.IncludeBotMessages"/> is on: in his direct and group conversations, as a mention (a search match without a
/// user is taken only when the replies answer shows the bot message itself), as a reply in a thread he follows, and as a context line;
/// when it carries a user id, its sender name is the <c>users.info</c> name of that user (for a bot user Slack gives the bot's name;
/// such a name with Slack markup or an id-shaped word counts as no name, <see cref="SlackBotNameRule"/>)
/// and whether it counts as from a bot is that answer's <c>is_bot</c>, so a person posting through an app stays the person; the name
/// it carries itself (<c>bot_profile.name</c>, else <c>username</c>, cleaned by the client) is only the fallback when it has no user
/// id or the lookup gives no name (also beyond the name lookup cap), and without a <c>users.info</c> answer a <c>bot_id</c> or the
/// subtype means a bot. Its address is its user id, else its bot id; it leaves the reader marked
/// <see cref="SourceMessage.IsFromBot"/> by that rule. With the switch off, a direct, group, thread or mention message that carries a
/// <c>bot_id</c> or the subtype and a user id is decided by that user's <c>is_bot</c> (from the cache or this pass, else looked up
/// before the decision, within the lookup cap); when no lookup can be made (cap reached, rate limit, failure, a stop) the message is
/// put back with <see cref="SlackPass.Defer"/> and its user is listed in the cache (<see cref="SlackUserNameCache.HoldBack"/>), and
/// every later pass looks the listed users up first, before any other lookup, fewest failures first; after
/// <see cref="SlackDefaults.MaxBotCheckFailures"/> passes in which that user's own lookup failed (a cap, a rate limit or a stop does
/// not count), the bot id decides and the message is skipped. A bot message without a user id is a bot's; a context line is decided
/// with what is known, without a lookup. A message read with the switch on whose lookup then shows a bot is marked as such. With the
/// switch off no bot message is read, found as a mention or used as context.
/// Skipped: edits and other subtypes except thread broadcasts, file shares and bot messages, messages without a user id or a bot id,
/// his own messages (every message whose user id is his, also one an app posted with his token), messages already stored, and messages whose user id or thread timestamp is not in
/// Slack's alphabet (the client drops or neutralises them and counts them on each page; the reader checks again as a second line and
/// logs the total as a count). Every page walk stops at its page limit or when Slack repeats its page cursor. An account
/// without a valid own user id is not read. The mode used is the stricter of the given mode and the account's effective mode; a stored
/// message excluded from AI is read again like a notify-only one. At most 50 messages per pass (decision D14); of the messages at or
/// before the account's backlog boundary only those within its budget are taken, newest first inside each conversation, the rest of the
/// backlog window counts as handled; the later messages found are delivered, oldest first inside each conversation; both are taken
/// in turns across conversations, so one busy conversation does not keep the others out (<see cref="SlackPass"/>); a delivered backlog message is marked
/// <see cref="SourceMessage.IsChatBacklog"/>, and the result says when the whole backlog window has been walked. Cursors advance only over handled items (D15). A
/// refused token stops at once and asks for a new one; a rate limit, another failure or a cancelled token (the caller's time limit
/// for the account; reported as <c>SlackRateLimited</c>) stops the account and keeps what was read; a
/// search that is not allowed or restricted leaves A and D working and says so. Full text and context leave the reader only in
/// <see cref="SourceProcessingMode.Distill"/> mode; in <see cref="SourceProcessingMode.NotifyOnly"/> only the preview of design
/// Amendment A leaves it (or a label key for a message without text), and nothing at all when the account's preview is switched off.
/// A message whose external id is among the account's references excluded from AI never becomes a context line (neither its text nor
/// its sender name); a context message Distill never captured (older than a cursor, or not addressed to the owner) was never flagged
/// and may be context, as the design allows. No message at or before the retention floor is used as a context line: its reference,
/// and with it its exclusion from AI, may have been purged. Every context line carries its own external id. Before a text is used (body, context line
/// or preview) Slack's markup is replaced (<see cref="SlackMarkup"/>, names from the cache only, no extra call), so no raw user or
/// channel id is handed on in a text. The context of a thread message is its parent, found by the thread timestamp, and up to two
/// earlier replies by timestamp; nothing relies on the order of a <c>conversations.replies</c> answer (Slack documents <c>ts</c> as
/// "a thread's parent message or a message in the thread"; that the parent comes first is shown only in its example). Log lines carry the account id and counts only.
/// Read state and answered flag (feature F37, owner decision of 2026-12-10): the owner's own messages the steps see (in his direct and
/// group conversations, in the threads he follows, and his own recent messages found by search, there with the thread they sit in)
/// are kept without text. A message counts as answered by <see cref="SlackAnswerRule"/>: in a direct or group conversation any later
/// own message there, elsewhere only a later own message in its thread (a message an app or bot posted with his token does not count);
/// with a read-state request (one of the account's switches on) a new message is handed out with that fact
/// (<see cref="SourceMessage.AnsweredAtCapture"/>) and the stored notes listed there get it too. The read
/// state comes only from <c>conversations.info</c> (<c>last_read</c>, needs only <c>im:read</c>/<c>mpim:read</c>), only for notes of a
/// direct or group conversation the conversation list named in this pass that are not thread replies (<c>last_read</c> is per
/// conversation, so a thread reply below it may never have been opened), at most <see cref="SlackDefaults.MaxReadStateInfoCallsPerPass"/>
/// conversations per pass (those of the newest notes first), and only while the pass did not stop: a message at or before
/// <c>last_read</c> is read, a later one unread. A failed info call gives no state; a rate limit ends the info calls without stopping the
/// pass or changing its error; a refused token ends the pass like any refused call. Channel and thread notes never get a read state
/// (Distill does not request <c>channels:read</c>), and <c>conversations.history</c> is never called on a channel. The recheck on the
/// owner's return (<see cref="CheckReadStatesAsync"/>) asks the same per note: <c>conversations.info</c> and one history page after
/// the message for a direct or group conversation, one replies page of its thread after the message otherwise.
/// </summary>
/// <param name="client">The read-only Slack client</param>
/// <param name="names">Cached display names</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">Logs counts without content</param>
public sealed class SlackChatReader(
    SlackApiClient client, SlackUserNameCache names, IDistillClock clock, ILogger<SlackChatReader> logger) : IChatSourceKindReader, IChatReadStateReader
{
    private const long ChatUid = 0;
    private const int FirstSearchPage = 1;
    private const string ImageMimePrefix = "image/";
    private const string AudioMimePrefix = "audio/";
    private const string VideoMimePrefix = "video/";
    private const int ThreadContextReplies = 2;

    private static readonly IReadOnlySet<string> NoKnownIds = new HashSet<string>(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<Guid, int> _nameLookups = new();

    public SourceKind Kind => SourceKind.Slack;

    public async Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null)
    {
        if (!ChatMessageId.IsSlackId(account.ExternalUserId))
        {
            logger.LogWarning("Slack source account {AccountId} has no valid own user id; nothing was read", account.Id);
            return new ChatFetchResult([], cursors, SourceAccountErrors.SlackUnavailable, false, 0);
        }

        var pass = new SlackPass(
            account, credential.Secret, StricterMode(mode, account), cursors, knownExternalIds, aiExcludedExternalIds, clock.UtcNow);
        _nameLookups[account.Id] = 0;
        var readStates = new Dictionary<string, SourceReadState>(StringComparer.Ordinal);
        try
        {
            await LookUpWaitingUsersAsync(pass, cancellationToken);
            await ReadDirectConversationsAsync(pass, cancellationToken);
            if (!pass.Stopped && !pass.SearchDisabled)
            {
                await ReadMentionsAsync(pass, cancellationToken);
            }

            if (!pass.Stopped && !pass.SearchDisabled)
            {
                await DiscoverThreadsAsync(pass, cancellationToken);
            }

            if (!pass.Stopped)
            {
                await ReadThreadsAsync(pass, cancellationToken);
            }

            if (readState is not null && !pass.Stopped)
            {
                await AskLastReadAsync(pass, readState, readStates, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StopForTimeLimit(pass);
        }

        if (pass.SignInRequired)
        {
            return new ChatFetchResult([], cursors, SourceAccountErrors.SignInRequired, true, 0);
        }

        var (selected, skipped) = pass.Select();
        if (skipped > 0)
        {
            logger.LogInformation(
                "A Slack pass of source account {AccountId} skipped {SkippedFirstRun} messages from before its backlog boundary", account.Id, skipped);
        }

        var messages = new List<SourceMessage>();
        foreach (var candidate in selected)
        {
            var message = await ToSourceMessageAsync(pass, candidate, cancellationToken);
            messages.Add(message with
            {
                IsChatBacklog = pass.IsBacklog(candidate.Ts),
                AnsweredAtCapture = readState is not null && SlackAnswerRule.IsAnswered(
                    pass.OwnMessages, candidate.ConversationId, candidate.Ts, candidate.ThreadTs, SlackAnswerRule.IsDirect(candidate.Context)),
            });
        }

        if (pass.MalformedSkipped > 0)
        {
            logger.LogWarning(
                "The Slack pass of source account {AccountId} skipped {MalformedCount} messages with a malformed id",
                account.Id, pass.MalformedSkipped);
        }

        if (pass.HeldBack > 0 || pass.DecidedByBotId > 0)
        {
            logger.LogInformation(
                "The Slack pass of source account {AccountId} held back {HeldBackCount} messages until a lookup decides whether a bot sent them and decided {DecidedByBotIdCount} by their bot id after repeated failed lookups",
                account.Id, pass.HeldBack, pass.DecidedByBotId);
        }

        var checkedStates = readState is null ? null : new ChatReadStateCheck(readStates, AnsweredOf(pass.OwnMessages, readState));
        return new ChatFetchResult(messages, pass.Cursors(), pass.LastError, false, skipped, pass.BacklogWalked(), ReadStates: checkedStates);
    }

    public async Task<ChatReadStateCheck> CheckReadStatesAsync(
        SourceAccount account, MailboxCredential credential, IReadOnlyList<ChatReadStateCandidate> candidates,
        CancellationToken cancellationToken)
    {
        if (!ChatMessageId.IsSlackId(account.ExternalUserId))
        {
            return ChatReadStateCheck.Empty;
        }

        var states = new Dictionary<string, SourceReadState>(StringComparer.Ordinal);
        var answered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in candidates.Take(SlackDefaults.MaxRecheckCandidates))
        {
            if (!ChatMessageId.TryParse(candidate.ExternalId, out var conversationId, out var ts))
            {
                continue;
            }

            var direct = SlackAnswerRule.IsDirect(candidate.ChatContext);
            if (direct && IsTopLevel(candidate, ts))
            {
                var lastRead = await client.ConversationLastReadAsync(account.Id, credential.Secret, conversationId, cancellationToken);
                switch (lastRead.Kind)
                {
                    case SlackCallKind.SignInRequired:
                        return ChatReadStateCheck.RefusedSignIn;
                    case SlackCallKind.RateLimited:
                        return new ChatReadStateCheck(states, answered);
                }

                if (lastRead.IsOk)
                {
                    states[candidate.ExternalId] = StateOf(ts, lastRead.Value);
                }
            }

            if (candidate.SourceAnswered)
            {
                continue;
            }

            var page = direct
                ? await client.HistoryAsync(
                    account.Id, credential.Secret, conversationId, ts, null, SlackDefaults.RecheckAnswerPageLimit, cancellationToken)
                : await client.RepliesAsync(
                    account.Id, credential.Secret, conversationId, candidate.ThreadTs ?? ts, ts, SlackDefaults.RecheckAnswerPageLimit, null,
                    cancellationToken);
            switch (page.Kind)
            {
                case SlackCallKind.SignInRequired:
                    return ChatReadStateCheck.RefusedSignIn;
                case SlackCallKind.RateLimited:
                    return new ChatReadStateCheck(states, answered);
            }

            var own = page.IsOk
                ? page.Value.Items
                    .Where(message => IsWellFormed(message) && !IsBot(message) && string.Equals(message.UserId, account.ExternalUserId, StringComparison.Ordinal))
                    .Select(message => new SlackOwnMessage(conversationId, message.Ts, message.ThreadTs ?? message.Ts))
                    .ToList()
                : [];
            if (SlackAnswerRule.IsAnswered(own, conversationId, ts, candidate.ThreadTs, direct))
            {
                answered.Add(candidate.ExternalId);
            }
        }

        return new ChatReadStateCheck(states, answered);
    }

    private async Task AskLastReadAsync(
        SlackPass pass, IReadOnlyList<ChatReadStateCandidate> candidates, Dictionary<string, SourceReadState> states,
        CancellationToken cancellationToken)
    {
        var byConversation = new Dictionary<string, List<(string ExternalId, string Ts)>>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var candidate in candidates)
        {
            if (!SlackAnswerRule.IsDirect(candidate.ChatContext)
                || !ChatMessageId.TryParse(candidate.ExternalId, out var conversationId, out var ts)
                || !IsTopLevel(candidate, ts)
                || !pass.DirectConversationIds.Contains(conversationId))
            {
                continue;
            }

            if (!byConversation.TryGetValue(conversationId, out var notes))
            {
                notes = [];
                byConversation[conversationId] = notes;
                order.Add(conversationId);
            }

            notes.Add((candidate.ExternalId, ts));
        }

        foreach (var conversationId in order.Take(SlackDefaults.MaxReadStateInfoCallsPerPass))
        {
            if (pass.Stopped)
            {
                return;
            }

            var lastRead = await client.ConversationLastReadAsync(pass.Account.Id, pass.Token, conversationId, cancellationToken);
            if (lastRead.Kind == SlackCallKind.SignInRequired)
            {
                pass.Accept(lastRead, search: false);
                return;
            }

            if (lastRead.Kind == SlackCallKind.RateLimited)
            {
                logger.LogInformation(
                    "The read state of Slack source account {AccountId} was rate limited; {Asked} of {Conversations} conversations asked",
                    pass.Account.Id, order.IndexOf(conversationId), order.Count);
                return;
            }

            if (!lastRead.IsOk)
            {
                continue;
            }

            foreach (var (externalId, ts) in byConversation[conversationId])
            {
                states[externalId] = StateOf(ts, lastRead.Value);
            }
        }
    }

    private static IReadOnlySet<string> AnsweredOf(IReadOnlyList<SlackOwnMessage> own, IReadOnlyList<ChatReadStateCandidate> candidates)
    {
        var answered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in candidates)
        {
            if (!candidate.SourceAnswered
                && ChatMessageId.TryParse(candidate.ExternalId, out var conversationId, out var ts)
                && SlackAnswerRule.IsAnswered(own, conversationId, ts, candidate.ThreadTs, SlackAnswerRule.IsDirect(candidate.ChatContext)))
            {
                answered.Add(candidate.ExternalId);
            }
        }

        return answered;
    }

    private static bool IsTopLevel(ChatReadStateCandidate candidate, string ts) => candidate.ThreadTs is null || candidate.ThreadTs == ts;

    private static SourceReadState StateOf(string ts, string lastRead) =>
        SlackTimestamp.Compare(ts, lastRead) <= 0 ? SourceReadState.Read : SourceReadState.Unread;

    public async Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken)
    {
        if (!ChatMessageId.TryParse(messageRef.ExternalId, out var conversationId, out var ts))
        {
            return new ChatStoredFetch(ChatStoredStatus.Gone);
        }

        var mode = messageRef.ExcludedFromAi ? SourceProcessingMode.NotifyOnly : StricterMode(SourceProcessingMode.Distill, account);
        var pass = new SlackPass(account, credential.Secret, mode, [], NoKnownIds, aiExcludedExternalIds, clock.UtcNow);
        try
        {
            return await ReadStoredAsync(pass, messageRef, conversationId, ts, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }
    }

    private async Task<ChatStoredFetch> ReadStoredAsync(
        SlackPass pass, MessageRef messageRef, string conversationId, string ts, CancellationToken cancellationToken)
    {
        var account = pass.Account;
        string? next = null;
        for (var page = 0; page < SlackDefaults.MaxRereadPages; page++)
        {
            var result = await client.RepliesAsync(
                account.Id, pass.Token, conversationId, ts, null, SlackDefaults.RepliesContextLimit, next, cancellationToken);
            switch (result.Kind)
            {
                case SlackCallKind.ConversationGone:
                    return new ChatStoredFetch(ChatStoredStatus.Gone);
                case SlackCallKind.SignInRequired:
                    return new ChatStoredFetch(ChatStoredStatus.SignInRequired);
                case SlackCallKind.RateLimited or SlackCallKind.MissingScope:
                    return new ChatStoredFetch(ChatStoredStatus.Unavailable);
                case not SlackCallKind.Ok:
                    return new ChatStoredFetch(ChatStoredStatus.Failed);
            }

            var items = result.Value!.Items.Where(IsWellFormed).ToList();
            var index = IndexOf(items, ts);
            if (index >= 0 && SenderIdOf(items[index]) is not null)
            {
                var message = items[index];
                var inThread = message.ThreadTs is not null && message.ThreadTs != message.Ts;
                var context = messageRef.ChatContext ?? ChatContext.DirectMessage;
                var earlier = inThread ? ThreadContext(pass, conversationId, items, index) : Earlier(pass, conversationId, items, index);
                var candidate = Candidate(pass, conversationId, message, context, ChatSubject.LabelOf(messageRef.Subject), inThread, earlier);
                var built = await ToSourceMessageAsync(pass, candidate, cancellationToken);
                return new ChatStoredFetch(ChatStoredStatus.Found, built with { Subject = messageRef.Subject });
            }

            next = result.Value.NextCursor;
            if (next is null)
            {
                break;
            }
        }

        return new ChatStoredFetch(ChatStoredStatus.Gone);
    }

    private async Task ReadDirectConversationsAsync(SlackPass pass, CancellationToken cancellationToken)
    {
        var conversations = new List<SlackConversation>();
        string? cursor = null;
        var complete = false;
        for (var page = 0; page < SlackDefaults.MaxConversationListPages; page++)
        {
            var result = await client.ListDirectConversationsAsync(
                pass.Account.Id, pass.Token, cursor, SlackDefaults.ConversationListLimit, cancellationToken);
            if (!pass.Accept(result, search: false))
            {
                return;
            }

            conversations.AddRange(result.Value!.Items);
            pass.MalformedSkipped += result.Value.Malformed;
            var following = result.Value.NextCursor;
            if (following is null)
            {
                complete = true;
                break;
            }

            if (following == cursor)
            {
                break;
            }

            cursor = following;
        }

        var byId = new Dictionary<string, SlackConversation>(StringComparer.Ordinal);
        foreach (var conversation in conversations)
        {
            byId[conversation.Id] = conversation;
            pass.DirectConversationIds.Add(conversation.Id);
            pass.EnsureCursor(ChatCursorKind.Conversation, conversation.Id, string.Empty, string.Empty, pass.WindowStartTs);
        }

        pass.BacklogLeftUnread |= !complete;
        if (complete)
        {
            foreach (var stale in pass.CursorsOf(ChatCursorKind.Conversation).Where(stored => !byId.ContainsKey(stored.ConversationId)))
            {
                pass.Drop(stale);
            }
        }

        foreach (var conversationCursor in SelectConversations(pass))
        {
            if (pass.Stopped || pass.ConversationCalls >= SlackDefaults.MaxConversationCallsPerPass)
            {
                return;
            }

            await ReadConversationAsync(pass, conversationCursor, byId[conversationCursor.ConversationId], cancellationToken);
        }
    }

    private static List<ChatCursor> SelectConversations(SlackPass pass)
    {
        var all = pass.CursorsOf(ChatCursorKind.Conversation).Where(cursor => pass.DirectConversationIds.Contains(cursor.ConversationId)).ToList();
        var reserved = all
            .OrderBy(cursor => cursor.LastPolledUtc ?? DateTime.MinValue)
            .ThenBy(cursor => cursor.ConversationId, StringComparer.Ordinal)
            .Take(SlackDefaults.ReservedOldestPolledCalls)
            .ToList();
        var active = all.Except(reserved)
            .OrderByDescending(cursor => cursor.LastActivityUtc ?? DateTime.MinValue)
            .ThenBy(cursor => cursor.LastPolledUtc ?? DateTime.MinValue)
            .ThenBy(cursor => cursor.ConversationId, StringComparer.Ordinal)
            .Take(SlackDefaults.MaxConversationCallsPerPass - reserved.Count);
        return reserved.Concat(active).ToList();
    }

    private async Task ReadConversationAsync(
        SlackPass pass, ChatCursor cursor, SlackConversation conversation, CancellationToken cancellationToken)
    {
        var newestFirst = new List<SlackMessage>();
        string? next = null;
        var pages = 0;
        var more = false;
        do
        {
            if (pass.ConversationCalls >= SlackDefaults.MaxConversationCallsPerPass)
            {
                return;
            }

            pass.ConversationCalls++;
            var result = await client.HistoryAsync(
                pass.Account.Id, pass.Token, cursor.ConversationId, cursor.LastTs ?? pass.WindowStartTs, next,
                SlackDefaults.HistoryPageLimit, cancellationToken);
            if (result.Kind == SlackCallKind.ConversationGone)
            {
                pass.Drop(cursor);
                return;
            }

            if (!pass.Accept(result, search: false))
            {
                return;
            }

            newestFirst.AddRange(result.Value!.Items);
            pass.MalformedSkipped += result.Value.Malformed;
            var following = result.Value.NextCursor;
            more = following is not null && following != next;
            next = following;
            pages++;
        }
        while (more && pages < SlackDefaults.MaxHistoryPagesPerConversation);

        if (more)
        {
            logger.LogWarning(
                "A Slack conversation of source account {AccountId} had more new messages than {Pages} pages; the oldest were skipped",
                pass.Account.Id, pages);
        }

        cursor.LastPolledUtc = pass.NowUtc;
        foreach (var own in newestFirst.Where(message => IsWellFormed(message) && IsOwn(message.UserId, pass) && !IsBot(message)))
        {
            pass.NoteOwnMessage(cursor.ConversationId, own.Ts, own.ThreadTs);
        }

        var messages = new List<SlackMessage>();
        foreach (var message in Enumerable.Reverse(newestFirst)
            .Where(message => SlackTimestamp.IsNewer(message.Ts, cursor.LastTs))
            .DistinctBy(message => message.Ts, StringComparer.Ordinal))
        {
            if (IsWellFormed(message))
            {
                messages.Add(message);
                continue;
            }

            pass.MalformedSkipped++;
            pass.Skip(cursor, message.Ts);
        }

        if (messages.Count == 0)
        {
            return;
        }

        if (!conversation.IsGroup && (await UserOfAsync(pass, conversation.PartnerUserId, cancellationToken))?.Name is { Length: > 0 } partnerName)
        {
            cursor.ConversationLabel = SlackPass.Label(partnerName);
        }

        var context = conversation.IsGroup ? ChatContext.GroupMessage : ChatContext.DirectMessage;
        for (var index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            cursor.LastActivityUtc = Later(cursor.LastActivityUtc, SlackTimestamp.ToUtc(message.Ts));
            if (message.ThreadTs == message.Ts && message.ReplyCount > 0)
            {
                var thread = pass.EnsureCursor(ChatCursorKind.Thread, conversation.Id, message.Ts, cursor.ConversationLabel, message.Ts);
                thread.FollowUntilUtc = Later(thread.FollowUntilUtc, pass.NowUtc.AddDays(SlackDefaults.ThreadFollowDays));
            }

            if (IsSkipped(message, pass))
            {
                pass.Skip(cursor, message.Ts);
                continue;
            }

            if (!await PassesBotSwitchAsync(pass, cursor, conversation.Id, message, cancellationToken))
            {
                continue;
            }

            pass.AddCandidate(
                cursor,
                Candidate(pass, conversation.Id, message, context, cursor.ConversationLabel, inThread: false, Earlier(pass, conversation.Id, messages, index)));
        }
    }

    private async Task ReadMentionsAsync(SlackPass pass, CancellationToken cancellationToken)
    {
        var cursor = pass.EnsureCursor(ChatCursorKind.MentionSearch, string.Empty, string.Empty, string.Empty, null);
        var query = string.Format(CultureInfo.InvariantCulture, SlackApiConstants.MentionQueryFormat, pass.SelfUserId);
        var found = await SearchAsync(pass, cursor, query, cancellationToken);
        if (found is null)
        {
            return;
        }

        var matches = found.Where(match => cursor.LastTs is null || SlackTimestamp.IsNewer(match.Ts, cursor.LastTs)).ToList();
        var laterOldestFirst = matches.Where(match => !pass.IsBacklog(match.Ts));
        var backlogNewestFirst = matches.Where(match => pass.IsBacklog(match.Ts)).Reverse();
        foreach (var match in laterOldestFirst.Concat(backlogNewestFirst))
        {
            var externalId = ChatMessageId.Build(match.ChannelId, match.Ts);
            if (pass.Stopped)
            {
                pass.Defer(cursor, match.Ts, externalId);
                continue;
            }

            if (match.UserId is not null && !ChatMessageId.IsSlackId(match.UserId))
            {
                pass.MalformedSkipped++;
                pass.Skip(cursor, match.Ts);
                continue;
            }

            if (pass.DirectConversationIds.Contains(match.ChannelId) || IsOwn(match.UserId, pass) || (match.UserId is null && !pass.IncludeBots)
                || pass.Known.Contains(externalId))
            {
                pass.Skip(cursor, match.Ts);
                continue;
            }

            if (pass.MentionCalls >= SlackDefaults.MaxMentionRepliesCallsPerPass)
            {
                pass.Defer(cursor, match.Ts, externalId);
                continue;
            }

            pass.MentionCalls++;
            var label = ChannelLabel(match);
            SlackCallResult<SlackPage<SlackMessage>> replies;
            try
            {
                replies = await client.RepliesAsync(
                    pass.Account.Id, pass.Token, match.ChannelId, match.Ts, null, SlackDefaults.RepliesContextLimit, null, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                StopForTimeLimit(pass);
                pass.Defer(cursor, match.Ts, externalId);
                continue;
            }

            if (replies.Kind == SlackCallKind.ConversationGone)
            {
                pass.Skip(cursor, match.Ts);
                continue;
            }

            IReadOnlyList<SlackMessage> thread = [];
            if (pass.Accept(replies, search: false))
            {
                pass.MalformedSkipped += replies.Value!.Malformed;
                thread = replies.Value.Items.Where(IsWellFormed).ToList();
            }
            else if (pass.Stopped)
            {
                pass.Defer(cursor, match.Ts, externalId);
                continue;
            }

            var index = IndexOf(thread, match.Ts);
            var inAnswer = index >= 0 && SenderIdOf(thread[index]) is not null;
            if (!inAnswer && match.UserId is null)
            {
                pass.Skip(cursor, match.Ts);
                continue;
            }

            var target = inAnswer ? thread[index] : new SlackMessage(match.Ts, match.UserId, match.Text, null, null, null, 0, null);
            if (IsOwn(target.UserId, pass))
            {
                pass.Skip(cursor, match.Ts);
                continue;
            }

            if (!await PassesBotSwitchAsync(pass, cursor, match.ChannelId, target, cancellationToken))
            {
                continue;
            }

            var inThread = target.ThreadTs is { } threadTs && (threadTs != target.Ts || target.ReplyCount > 0);
            if (inThread)
            {
                var threadCursor = pass.EnsureCursor(ChatCursorKind.Thread, match.ChannelId, target.ThreadTs!, label, match.Ts);
                threadCursor.FollowUntilUtc = Later(
                    threadCursor.FollowUntilUtc, SlackTimestamp.ToUtc(match.Ts).AddDays(SlackDefaults.ThreadFollowDays));
            }

            IReadOnlyList<SlackMessage> earlier = index < 0
                ? []
                : inThread ? ThreadContext(pass, match.ChannelId, thread, index) : Earlier(pass, match.ChannelId, thread, index);
            pass.AddCandidate(cursor, Candidate(pass, match.ChannelId, target, ChatContext.Mention, label, inThread, earlier));
        }
    }

    private async Task DiscoverThreadsAsync(SlackPass pass, CancellationToken cancellationToken)
    {
        var cursor = pass.EnsureCursor(ChatCursorKind.OwnMessageSearch, string.Empty, string.Empty, string.Empty, null);
        var query = string.Format(CultureInfo.InvariantCulture, SlackApiConstants.OwnMessagesQueryFormat, pass.SelfUserId);
        var matches = await SearchAsync(pass, cursor, query, cancellationToken);
        if (matches is null)
        {
            return;
        }

        foreach (var match in matches.Where(match => SlackTimestamp.IsNewer(match.Ts, cursor.LastTs)))
        {
            if (pass.Stopped || pass.DiscoveryCalls >= SlackDefaults.MaxDiscoveryCallsPerPass)
            {
                pass.BacklogLeftUnread = true;
                return;
            }

            if (pass.DirectConversationIds.Contains(match.ChannelId))
            {
                pass.Skip(cursor, match.Ts);
                continue;
            }

            pass.DiscoveryCalls++;
            var replies = await client.RepliesAsync(
                pass.Account.Id, pass.Token, match.ChannelId, match.Ts, null, SlackDefaults.DiscoveryRepliesLimit, null, cancellationToken);
            if (replies.Kind != SlackCallKind.ConversationGone && !pass.Accept(replies, search: false) && pass.Stopped)
            {
                return;
            }

            if (replies.IsOk)
            {
                pass.MalformedSkipped += replies.Value.Malformed;
            }

            if (replies.IsOk && replies.Value.Items.FirstOrDefault() is { } parent)
            {
                if (IsOwn(match.UserId, pass))
                {
                    pass.NoteOwnMessage(match.ChannelId, match.Ts, parent.Ts);
                }

                FollowOwnMessage(pass, match, parent);
            }

            pass.Skip(cursor, match.Ts);
        }
    }

    private static void FollowOwnMessage(SlackPass pass, SlackSearchMatch match, SlackMessage parent)
    {
        var sentUtc = SlackTimestamp.ToUtc(match.Ts);
        if (parent.Ts != match.Ts || parent.ReplyCount > 0)
        {
            var thread = pass.EnsureCursor(ChatCursorKind.Thread, match.ChannelId, parent.Ts, ChannelLabel(match), match.Ts);
            pass.StartNoLaterThan(thread, match.Ts);
            thread.FollowUntilUtc = Later(thread.FollowUntilUtc, sentUtc.AddDays(SlackDefaults.ThreadFollowDays));
            return;
        }

        var ownPostUntil = sentUtc.AddDays(SlackDefaults.OwnPostFollowDays);
        if (ownPostUntil > pass.NowUtc)
        {
            var post = pass.EnsureCursor(ChatCursorKind.Thread, match.ChannelId, match.Ts, ChannelLabel(match), match.Ts);
            pass.StartNoLaterThan(post, match.Ts);
            post.FollowUntilUtc = Later(post.FollowUntilUtc, ownPostUntil);
        }
    }

    private async Task ReadThreadsAsync(SlackPass pass, CancellationToken cancellationToken)
    {
        foreach (var expired in pass.CursorsOf(ChatCursorKind.Thread).Where(cursor => cursor.FollowUntilUtc is null || cursor.FollowUntilUtc <= pass.NowUtc))
        {
            pass.Drop(expired);
        }

        var threads = pass.CursorsOf(ChatCursorKind.Thread)
            .OrderBy(cursor => cursor.LastPolledUtc ?? DateTime.MinValue)
            .ThenBy(cursor => cursor.ConversationId, StringComparer.Ordinal)
            .ThenBy(cursor => cursor.ThreadTs, SlackTimestamp.Comparer)
            .Take(SlackDefaults.MaxThreadCallsPerPass)
            .ToList();
        foreach (var cursor in threads)
        {
            if (pass.Stopped)
            {
                return;
            }

            var result = await client.RepliesAsync(
                pass.Account.Id, pass.Token, cursor.ConversationId, cursor.ThreadTs, cursor.LastTs, SlackDefaults.HistoryPageLimit, null,
                cancellationToken);
            if (result.Kind == SlackCallKind.ConversationGone)
            {
                pass.Drop(cursor);
                continue;
            }

            if (!pass.Accept(result, search: false))
            {
                continue;
            }

            cursor.LastPolledUtc = pass.NowUtc;
            pass.MalformedSkipped += result.Value!.Malformed;
            var thread = new List<SlackMessage>();
            foreach (var item in result.Value!.Items.DistinctBy(item => item.Ts, StringComparer.Ordinal))
            {
                if (IsWellFormed(item))
                {
                    thread.Add(item);
                }
                else if (item.Ts != cursor.ThreadTs && SlackTimestamp.IsNewer(item.Ts, cursor.LastTs))
                {
                    pass.MalformedSkipped++;
                    pass.Skip(cursor, item.Ts);
                }
            }

            for (var index = 0; index < thread.Count; index++)
            {
                var message = thread[index];
                if (message.Ts == cursor.ThreadTs || !SlackTimestamp.IsNewer(message.Ts, cursor.LastTs))
                {
                    continue;
                }

                if (string.Equals(message.UserId, pass.SelfUserId, StringComparison.Ordinal))
                {
                    if (!IsBot(message))
                    {
                        pass.NoteOwnMessage(cursor.ConversationId, message.Ts, message.ThreadTs ?? cursor.ThreadTs);
                    }

                    cursor.FollowUntilUtc = Later(cursor.FollowUntilUtc, SlackTimestamp.ToUtc(message.Ts).AddDays(SlackDefaults.ThreadFollowDays));
                    pass.Skip(cursor, message.Ts);
                    continue;
                }

                if (IsSkipped(message, pass))
                {
                    pass.Skip(cursor, message.Ts);
                    continue;
                }

                if (!await PassesBotSwitchAsync(pass, cursor, cursor.ConversationId, message, cancellationToken))
                {
                    continue;
                }

                pass.AddCandidate(
                    cursor,
                    Candidate(
                        pass, cursor.ConversationId, message, ChatContext.ThreadReply, cursor.ConversationLabel, inThread: true,
                        ThreadContext(pass, cursor.ConversationId, thread, index)));
            }
        }
    }

    private async Task<IReadOnlyList<SlackSearchMatch>?> SearchAsync(
        SlackPass pass, ChatCursor cursor, string baseQuery, CancellationToken cancellationToken)
    {
        var fromTs = cursor.LastTs is { } last && SlackTimestamp.IsNewer(last, pass.WindowStartTs) ? last : pass.WindowStartTs;
        var afterDate = SlackTimestamp.ToUtc(fromTs).Date.AddDays(-SlackDefaults.SearchOverlapDays)
            .ToString(SlackApiConstants.SearchDateFormat, CultureInfo.InvariantCulture);
        var query = string.Format(CultureInfo.InvariantCulture, SlackApiConstants.WindowedQueryFormat, baseQuery, afterDate);
        var matches = new List<SlackSearchMatch>();
        var pagesWithNewMatches = 0;
        var walkedToTheEnd = false;
        for (var page = FirstSearchPage;
             page <= SlackDefaults.MaxSearchPagesWalked && pagesWithNewMatches < SlackDefaults.MaxSearchPages;
             page++)
        {
            var result = await client.SearchMessagesAsync(pass.Account.Id, pass.Token, query, page, SlackDefaults.SearchPageCount, cancellationToken);
            if (!pass.Accept(result, search: true))
            {
                return null;
            }

            var found = result.Value!.Matches;
            pass.MalformedSkipped += result.Value.Malformed;
            matches.AddRange(found);
            if (found.Any(match => SlackTimestamp.IsNewer(match.Ts, fromTs)))
            {
                pagesWithNewMatches++;
            }

            if (page >= result.Value.Pages || found.Count == 0)
            {
                walkedToTheEnd = true;
                break;
            }
        }

        pass.BacklogLeftUnread |= !walkedToTheEnd;
        return matches
            .Where(match => SlackTimestamp.IsNewer(match.Ts, pass.WindowStartTs))
            .DistinctBy(match => ChatMessageId.Build(match.ChannelId, match.Ts))
            .OrderBy(match => match.Ts, SlackTimestamp.Comparer)
            .ToList();
    }

    private async Task<SourceMessage> ToSourceMessageAsync(SlackPass pass, SlackCandidate candidate, CancellationToken cancellationToken)
    {
        var (sender, senderIsBot) = await SenderAsync(pass, candidate.IsBot, candidate.BotName, candidate.NameUserId, cancellationToken);
        var subject = candidate.Context switch
        {
            ChatContext.DirectMessage => candidate.Label.Length > 0 ? candidate.Label : sender,
            ChatContext.GroupMessage => string.Empty,
            _ => ChatSubject.Build(candidate.Label, candidate.InThread),
        };
        var context = new List<ChatContextLine>();
        if (pass.WithText)
        {
            foreach (var line in candidate.ContextMessages)
            {
                var (lineSender, lineIsBot) = await SenderAsync(pass, IsBot(line), line.BotName, line.UserId, cancellationToken);
                context.Add(new ChatContextLine(
                    ChatMessageId.Build(candidate.ConversationId, line.Ts), lineSender, Render(pass, line.Text), lineIsBot));
            }
        }

        return new SourceMessage(
            ChatUid, candidate.ExternalId, sender, candidate.SenderId, subject, SlackTimestamp.ToUtc(candidate.Ts),
            BodyFor(pass, candidate), false, MessagePlatform.Slack, candidate.Context, context, candidate.ThreadTs,
            ContentLabelFor(pass, candidate), IsFromBot: senderIsBot);
    }

    private async Task<(string Name, bool IsBot)> SenderAsync(
        SlackPass pass, bool carriesBot, string carriedName, string? userId, CancellationToken cancellationToken)
    {
        var user = await UserOfAsync(pass, userId, cancellationToken);
        var name = user is { Name.Length: > 0 } ? user.Name : carriedName;
        return (name, user?.IsBot ?? carriesBot);
    }

    private SlackUserInfo? KnownUser(SlackPass pass, string userId) =>
        pass.UsersOfThisPass.TryGetValue(userId, out var known) && known is not null ? known : names.TryGet(pass.Account.Id, userId);

    private async Task LookUpWaitingUsersAsync(SlackPass pass, CancellationToken cancellationToken)
    {
        if (pass.IncludeBots)
        {
            return;
        }

        foreach (var userId in names.WaitingUsers(pass.Account.Id))
        {
            if (pass.Stopped || pass.NamesUnavailable)
            {
                return;
            }

            await UserOfAsync(pass, userId, cancellationToken);
        }
    }

    private async Task<bool> PassesBotSwitchAsync(
        SlackPass pass, ChatCursor cursor, string conversationId, SlackMessage message, CancellationToken cancellationToken)
    {
        switch (await SenderKindAsync(pass, message, cancellationToken))
        {
            case SlackSenderKind.Bot:
                pass.Skip(cursor, message.Ts);
                return false;
            case SlackSenderKind.Unknown:
                pass.HeldBack++;
                pass.Defer(cursor, message.Ts, ChatMessageId.Build(conversationId, message.Ts));
                return false;
            default:
                return true;
        }
    }

    private async Task<SlackSenderKind> SenderKindAsync(SlackPass pass, SlackMessage message, CancellationToken cancellationToken)
    {
        if (pass.IncludeBots)
        {
            return SlackSenderKind.Person;
        }

        if (!ChatMessageId.IsSlackId(message.UserId))
        {
            return IsBot(message) ? SlackSenderKind.Bot : SlackSenderKind.Person;
        }

        if (KnownUser(pass, message.UserId) is { } known)
        {
            return known.IsBot ? SlackSenderKind.Bot : SlackSenderKind.Person;
        }

        if (!IsBot(message))
        {
            return SlackSenderKind.Person;
        }

        if (await UserOfAsync(pass, message.UserId, cancellationToken) is { } user)
        {
            return user.IsBot ? SlackSenderKind.Bot : SlackSenderKind.Person;
        }

        var failures = names.HoldBack(pass.Account.Id, message.UserId, pass.FailedLookups.Remove(message.UserId));
        if (failures < SlackDefaults.MaxBotCheckFailures)
        {
            return SlackSenderKind.Unknown;
        }

        pass.DecidedByBotId++;
        return SlackSenderKind.Bot;
    }

    private bool IsBotSender(SlackPass pass, SlackMessage message) =>
        ChatMessageId.IsSlackId(message.UserId) && KnownUser(pass, message.UserId) is { } user ? user.IsBot : IsBot(message);

    private static string? ContentLabelFor(SlackPass pass, SlackCandidate candidate) =>
        (pass.WithText || pass.WithPreview) && NotifyPreview.Build(candidate.Text).Length == 0 ? LabelFor(candidate.FirstFileMimeType) : null;

    private string Render(SlackPass pass, string text) =>
        SlackMarkup.Render(
            text,
            userId => KnownUser(pass, userId)?.Name is { Length: > 0 } known ? known : null);

    private string BodyFor(SlackPass pass, SlackCandidate candidate)
    {
        if (pass.WithText)
        {
            return Render(pass, candidate.Text);
        }

        if (!pass.WithPreview)
        {
            return string.Empty;
        }

        var preview = NotifyPreview.Build(Render(pass, candidate.Text));
        return preview.Length > 0 ? preview : LabelFor(candidate.FirstFileMimeType);
    }

    private static string LabelFor(string? mimeType) => mimeType switch
    {
        null => NotifyPreviewLabels.Other,
        _ when mimeType.StartsWith(ImageMimePrefix, StringComparison.OrdinalIgnoreCase) => NotifyPreviewLabels.Photo,
        _ when mimeType.StartsWith(AudioMimePrefix, StringComparison.OrdinalIgnoreCase) => NotifyPreviewLabels.Voice,
        _ when mimeType.StartsWith(VideoMimePrefix, StringComparison.OrdinalIgnoreCase) => NotifyPreviewLabels.Video,
        _ => NotifyPreviewLabels.File,
    };

    private async Task<SlackUserInfo?> UserOfAsync(SlackPass pass, string? userId, CancellationToken cancellationToken)
    {
        if (!ChatMessageId.IsSlackId(userId))
        {
            return null;
        }

        if (pass.UsersOfThisPass.TryGetValue(userId, out var known))
        {
            return known;
        }

        var user = names.TryGet(pass.Account.Id, userId);
        if (user is null && !pass.Stopped && !pass.NamesUnavailable && TakeNameLookup(pass.Account.Id))
        {
            SlackCallResult<SlackUserInfo> result;
            var cancelled = false;
            try
            {
                result = await client.UserInfoAsync(pass.Account.Id, pass.Token, userId, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                StopForTimeLimit(pass);
                cancelled = true;
                result = SlackCallResult<SlackUserInfo>.Fail(SlackCallKind.Failed);
            }

            if (result.IsOk)
            {
                var cleaned = CleanName(result.Value.Name);
                user = result.Value with { Name = result.Value.IsBot ? SlackBotNameRule.Usable(cleaned) : cleaned };
                names.Store(pass.Account.Id, userId, user);
            }
            else if (result.Kind is SlackCallKind.RateLimited or SlackCallKind.SignInRequired or SlackCallKind.Failed)
            {
                pass.NamesUnavailable = true;
                if (result.Kind == SlackCallKind.Failed && !cancelled)
                {
                    pass.FailedLookups.Add(userId);
                }
            }
        }

        pass.UsersOfThisPass[userId] = user;
        return user;
    }

    private bool TakeNameLookup(Guid accountId)
    {
        var used = _nameLookups.GetValueOrDefault(accountId);
        if (used >= SlackDefaults.MaxNameLookupsPerPass)
        {
            return false;
        }

        _nameLookups[accountId] = used + 1;
        return true;
    }

    private void StopForTimeLimit(SlackPass pass)
    {
        if (pass.Stopped)
        {
            return;
        }

        pass.StopForTimeLimit();
        logger.LogWarning(
            "Reading Slack source account {AccountId} reached its time limit of {Seconds} seconds; what was read is kept",
            pass.Account.Id, SlackDefaults.AccountReadTimeLimitSeconds);
    }

    private static SlackCandidate Candidate(
        SlackPass pass, string conversationId, SlackMessage message, ChatContext context, string label, bool inThread,
        IReadOnlyList<SlackMessage> earlier) =>
        new(
            ChatMessageId.Build(conversationId, message.Ts),
            conversationId,
            message.Ts,
            SenderIdOf(message)!,
            message.Text,
            context,
            label,
            inThread,
            pass.WithText ? earlier : [],
            message.FirstFileMimeType,
            inThread ? message.ThreadTs : null,
            message.UserId,
            IsBot(message),
            message.BotName);

    private IReadOnlyList<SlackMessage> Earlier(SlackPass pass, string conversationId, IReadOnlyList<SlackMessage> messages, int index) =>
        messages.Take(index).Where(message => IsContextMessage(pass, conversationId, message)).TakeLast(SlackDefaults.MaxContextLines).ToList();

    private IReadOnlyList<SlackMessage> ThreadContext(SlackPass pass, string conversationId, IReadOnlyList<SlackMessage> thread, int index)
    {
        var target = thread[index];
        var parent = thread.FirstOrDefault(message => message.Ts == target.ThreadTs && message.Ts != target.Ts);
        var replies = thread
            .Where(message => message.Ts != target.Ts && message.Ts != target.ThreadTs
                && SlackTimestamp.Compare(message.Ts, target.Ts) < 0 && IsContextMessage(pass, conversationId, message))
            .OrderBy(message => message.Ts, SlackTimestamp.Comparer)
            .TakeLast(ThreadContextReplies);
        return (parent is not null && IsContextMessage(pass, conversationId, parent) ? new[] { parent } : [])
            .Concat(replies)
            .ToList();
    }

    private static SourceProcessingMode StricterMode(SourceProcessingMode mode, SourceAccount account) =>
        mode == SourceProcessingMode.Distill
        && SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode) == SourceProcessingMode.Distill
            ? SourceProcessingMode.Distill
            : SourceProcessingMode.NotifyOnly;

    private static bool IsWellFormed(SlackMessage message) =>
        (message.UserId is null || ChatMessageId.IsSlackId(message.UserId))
        && (message.ThreadTs is null || ChatMessageId.IsTimestamp(message.ThreadTs));

    private static string CleanName(string? name) => TextSanitizer.CleanName(name, SlackDefaults.MaxNameChars);

    private static string ChannelLabel(SlackSearchMatch match) => ChatSubject.Channel(CleanName(match.ChannelName));

    private bool IsContextMessage(SlackPass pass, string conversationId, SlackMessage message) =>
        SlackTimestamp.IsNewer(message.Ts, pass.FloorTs)
        && SenderIdOf(message) is not null
        && (pass.IncludeBots || !IsBotSender(pass, message))
        && !pass.AiExcluded.Contains(ChatMessageId.Build(conversationId, message.Ts));

    private static bool IsSkipped(SlackMessage message, SlackPass pass) =>
        IsOwn(message.UserId, pass)
        || SenderIdOf(message) is null
        || (message.Subtype is not null
            && message.Subtype is not (SlackApiConstants.ThreadBroadcastSubtype or SlackApiConstants.FileShareSubtype
                or SlackApiConstants.BotMessageSubtype));

    private static bool IsBot(SlackMessage message) =>
        message.BotId is not null || message.Subtype == SlackApiConstants.BotMessageSubtype;

    private static string? SenderIdOf(SlackMessage message) =>
        message.UserId is { Length: > 0 } userId ? userId : IsBot(message) ? message.BotId : null;

    private static bool IsOwn(string? userId, SlackPass pass) => string.Equals(userId, pass.SelfUserId, StringComparison.Ordinal);

    private static int IndexOf(IReadOnlyList<SlackMessage> messages, string ts)
    {
        for (var index = 0; index < messages.Count; index++)
        {
            if (messages[index].Ts == ts)
            {
                return index;
            }
        }

        return -1;
    }

    private static DateTime Later(DateTime? current, DateTime candidate) =>
        current is { } value && value >= candidate ? value : candidate;
}
