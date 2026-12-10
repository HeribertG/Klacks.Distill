// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// The state of one read of one Telegram account (plan 1g1, section "Interruption, crash and scale"): the chat cursors by peer key and
/// the dialog-list row (watermark), the chats the scan found and which of them changed, the candidates, what each cursor met, the call
/// count and the stop state. The window starts seven days before the backlog boundary while backlog budget remains, at the boundary
/// otherwise (<see cref="ChatBacklog"/>), and never before the retention floor (<see cref="RetentionFloor"/>), so no message older than
/// the retention is taken. A dialog is classified before anything is keyed: archived chats, channels, Saved Messages,
/// Telegram's service account, bots while the account does not read them and chats the response did not name are left out, so a
/// channel never gets a key. A dialog whose top message came without a date counts as dated at the pass's start
/// (<see cref="TopDateOf"/>): it never ends the scan (<see cref="ScanStopsBefore"/>), and a new chat without a date is read, its cursor
/// is not placed at its top. <see cref="Select"/> takes the new backlog candidates up to the remaining budget, then the later new ones
/// up to the per-pass cap, both in turns across chats (<see cref="ChatTurns"/>; backlog newest first, later ones oldest first inside a
/// chat), counts stored ones as handled without a place, and moves every cursor over its unbroken run of handled items, so no cursor
/// passes an item it did not hand on. A group whose mention search was ended by its own search cap gives up the mentions below the
/// oldest one found (<see cref="GiveUpBelow"/>: they count as handled, so its cursor moves to just below that one and the found ones are
/// delivered from there); a group is entered only while all its search calls are left (<see cref="HasCallsFor"/>), so the calls of the
/// pass never cut a search, and a search cut otherwise (time limit, flood wait) blocks the cursor instead (<see cref="Block"/>). The watermark moves to the pass's start only when the scan was complete, nothing stopped, and
/// every changed chat was finished. A pass that reads the text (<see cref="WithText"/>: the account's owner switched AI on and the
/// stored account still says so) also holds what the context needs: the external ids excluded from AI
/// (<see cref="AiExcluded"/>, never a context line) and the retention floor, and it attaches the context lines of a candidate
/// (<see cref="SetContext"/>). For the read state of chat notes (feature F37) it keeps every chat of the scanned chat list with its
/// dialog (<see cref="ChatOf"/>, <see cref="ReadStateOf"/>: read up to Telegram's <c>read_inbox_max_id</c>) and the messages the owner
/// sent that the session saw (<see cref="NoteOutgoing"/>; a private chat's top message counts when it is his own), which answer a note
/// (<see cref="IsAnswered"/>: any later one in a private chat, a reply to it in a group).
/// </summary>
internal sealed class TelegramPass
{
    private readonly Dictionary<string, ChatCursor> _cursors = new(StringComparer.Ordinal);
    private readonly HashSet<ChatCursor> _dropped = [];
    private readonly Dictionary<ChatCursor, List<TelegramProgressItem>> _progress = [];
    private readonly Dictionary<string, TelegramCandidate> _candidates = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _newPerChat = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TelegramChatEntry> _chats = new(StringComparer.Ordinal);
    private readonly HashSet<string> _changed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _goneKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<(int Id, int? ReplyToId)>> _outgoing = new(StringComparer.Ordinal);
    private string? _stopError;
    private string? _warning;

    /// <param name="accountId">The account the cursors belong to</param>
    /// <param name="selfUserId">The account's own Telegram user id</param>
    /// <param name="includeBots">Whether bot messages are read (the account's switch at read time)</param>
    /// <param name="withText">Whether the pass reads the body and the context (the read mode is Text)</param>
    /// <param name="aiExcluded">External ids of the account's references excluded from AI; such a message is never a context line</param>
    /// <param name="backlog">The account's backlog state (boundary, taken count, closing)</param>
    /// <param name="cursors">The stored cursors; the pass works on copies, so the handed list stays as it was stored (a lost session
    /// hands it back unchanged)</param>
    /// <param name="known">External ids already stored for the account</param>
    /// <param name="nowUtc">The pass's start</param>
    internal TelegramPass(
        Guid accountId, long selfUserId, bool includeBots, bool withText, IReadOnlySet<string> aiExcluded, SourceAccount backlog,
        IReadOnlyList<ChatCursor> cursors, IReadOnlySet<string> known, DateTime nowUtc)
    {
        AccountId = accountId;
        SelfUserId = selfUserId;
        IncludeBots = includeBots;
        WithText = withText;
        AiExcluded = aiExcluded;
        Known = known;
        NowUtc = nowUtc;
        BoundaryUtc = ChatBacklog.BoundaryOf(backlog, nowUtc);
        BacklogBudget = ChatBacklog.Remaining(backlog, nowUtc);
        var floorUtc = RetentionFloor.Of(nowUtc, PipelineDefaults.NoteRetentionDays);
        FloorUtc = floorUtc;
        WindowStartUtc = RetentionFloor.NoEarlierThan(BacklogBudget > 0 ? ChatBacklog.WindowStart(BoundaryUtc) : BoundaryUtc, floorUtc);
        FirstReadBeforeUtc = RetentionFloor.NoEarlierThan(BoundaryUtc, floorUtc);
        foreach (var cursor in cursors)
        {
            if (cursor.CursorKind == ChatCursorKind.DialogList)
            {
                DialogList = Copy(cursor);
            }
            else if (cursor.CursorKind == ChatCursorKind.Conversation)
            {
                _cursors[cursor.ConversationId] = Copy(cursor);
            }
        }

        DialogList ??= new ChatCursor { Id = Guid.NewGuid(), SourceAccountId = accountId, CursorKind = ChatCursorKind.DialogList };
    }

    internal Guid AccountId { get; }

    internal long SelfUserId { get; }

    internal bool IncludeBots { get; }

    internal bool WithText { get; }

    internal IReadOnlySet<string> AiExcluded { get; }

    internal DateTime FloorUtc { get; }

    internal IReadOnlySet<string> Known { get; }

    internal DateTime NowUtc { get; }

    internal DateTime BoundaryUtc { get; }

    internal int BacklogBudget { get; }

    internal DateTime WindowStartUtc { get; }

    /// <summary>
    /// The instant before which the first read of a chat without a cursor looks: the backlog boundary, or the retention floor when that
    /// is later.
    /// </summary>
    internal DateTime FirstReadBeforeUtc { get; }

    /// <summary>
    /// How many messages before <see cref="FirstReadBeforeUtc"/> (the boundary, or the retention floor when that is later) the first read
    /// of a private chat asks for: the backlog budget left when the pass started
    /// (the same for every chat, so the selection takes them in turns), or one message while no budget is left (only to place the
    /// cursor).
    /// </summary>
    internal int BacklogFetchLimit => BacklogBudget > 0 ? BacklogBudget : TelegramDefaults.ProbeLimit;

    internal ChatCursor DialogList { get; }

    internal Dictionary<long, TelegramUserInfo> Users { get; } = [];

    internal int PeerCalls { get; private set; }

    internal bool ScanComplete { get; private set; }

    internal bool Stopped { get; private set; }

    internal bool SignInRequired { get; private set; }

    internal int? FloodWaitSeconds { get; private set; }

    /// <summary>
    /// The error of the stop, when the pass stopped; otherwise the warning of an incomplete scan (<see cref="ScanIncomplete"/>), or null.
    /// </summary>
    internal string? LastError => _stopError ?? _warning;

    internal int SkippedByRule { get; private set; }

    internal int GivenUpMentions { get; private set; }

    internal DateTime ScanStopUtc =>
        DialogList.LastActivityUtc is { } watermark && watermark.AddMinutes(-TelegramDefaults.WatermarkMarginMinutes) > WindowStartUtc
            ? watermark.AddMinutes(-TelegramDefaults.WatermarkMarginMinutes)
            : WindowStartUtc;

    /// <summary>
    /// The date of a dialog's top message; a dialog whose top message came without a date counts as dated at the pass's start, so it is
    /// never older than the window or the watermark.
    /// </summary>
    internal DateTime TopDateOf(TelegramDialog dialog) => HasDate(dialog.TopMessageUtc) ? dialog.TopMessageUtc : NowUtc;

    /// <summary>
    /// Whether the scan of the chat list may stop before the page that starts at <paramref name="next"/>: only when that page starts
    /// below the scan's stop date; a page start without a date never stops it.
    /// </summary>
    internal bool ScanStopsBefore(TelegramDialogOffset next) => HasDate(next.DateUtc) && next.DateUtc < ScanStopUtc;

    /// <summary>
    /// Whether a message is backlog: sent strictly before the boundary, the same comparison as the first read's history call (whose date
    /// offset returns messages sent before it), so a message sent in the boundary second is a later message, never backlog.
    /// </summary>
    internal bool IsBacklog(DateTime dateUtc) => dateUtc < BoundaryUtc;

    internal bool BeforeWindow(DateTime dateUtc) => dateUtc < WindowStartUtc;

    internal bool ChatCapReached(string peerKey) => _newPerChat.GetValueOrDefault(peerKey) >= TelegramDefaults.MaxNewMessagesPerPass;

    internal void AddUsers(IReadOnlyDictionary<long, TelegramUserInfo> users)
    {
        foreach (var (id, user) in users)
        {
            Users[id] = user;
        }
    }

    internal void AddDialogs(TelegramDialogPage page)
    {
        AddUsers(page.Users);
        foreach (var dialog in page.Dialogs)
        {
            if (LabelOf(dialog, page) is not { } label)
            {
                continue;
            }

            var key = dialog.Peer.Key;
            if (_chats.ContainsKey(key))
            {
                continue;
            }

            _chats[key] = new TelegramChatEntry(dialog, key, label);
            if (dialog.TopMessageOutgoing && dialog.Peer.Kind == TelegramPeerKind.User)
            {
                OutgoingOf(key).Add((dialog.TopMessageId, null));
            }

            var cursor = CursorOf(key);
            var topUtc = TopDateOf(dialog);
            if (cursor is null && topUtc < WindowStartUtc)
            {
                cursor = CreateCursor(key, label, dialog.TopMessageId);
            }
            else if (cursor is not null)
            {
                cursor.ConversationLabel = Label(label);
                cursor.LastActivityUtc = topUtc;
            }

            if (cursor is null || dialog.TopMessageId > LastIdOf(cursor))
            {
                _changed.Add(key);
            }
        }
    }

    internal IReadOnlyList<TelegramChatEntry> ChangedByPriority() =>
        _changed.Select(key => _chats[key])
            .OrderByDescending(entry => entry.Dialog.UnreadMentionsCount > 0)
            .ThenByDescending(entry => TopDateOf(entry.Dialog))
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .ToList();

    internal IReadOnlyList<TelegramChatEntry> ChangedByOldestPoll() =>
        _changed.Select(key => _chats[key])
            .OrderBy(entry => CursorOf(entry.Key)?.LastPolledUtc ?? DateTime.MinValue)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// The chat of the scanned chat list with this peer key (pinned or on a page this session read, changed or not), or null.
    /// </summary>
    internal TelegramChatEntry? ChatOf(string peerKey) => _chats.GetValueOrDefault(peerKey);

    /// <summary>
    /// Records a message the owner sent (feature F37): it answers the notes of a private chat below its id, and in a group the note it
    /// replies to.
    /// </summary>
    internal void NoteOutgoing(string peerKey, TelegramMessageInfo message)
    {
        if (message.Outgoing && !message.IsService)
        {
            OutgoingOf(peerKey).Add((message.Id, message.ReplyToId));
        }
    }

    /// <returns>Read when the chat was seen and Telegram counts the message as read there, unread when seen and not, null when the
    /// chat was not seen this session</returns>
    internal SourceReadState? ReadStateOf(string peerKey, int messageId) =>
        _chats.TryGetValue(peerKey, out var entry)
            ? messageId <= entry.Dialog.ReadInboxMaxId ? SourceReadState.Read : SourceReadState.Unread
            : null;

    /// <returns>True when a message the owner sent this session answers the message: in a private chat any later one, in a group one
    /// that replies to it</returns>
    internal bool IsAnswered(string peerKey, bool privateChat, int messageId) =>
        _outgoing.TryGetValue(peerKey, out var sent)
        && sent.Any(own => privateChat ? own.Id > messageId : own.ReplyToId == messageId);

    internal ChatCursor? CursorOf(string peerKey) =>
        _cursors.TryGetValue(peerKey, out var cursor) && !_dropped.Contains(cursor) ? cursor : null;

    internal ChatCursor CreateCursor(string peerKey, string label, int? startId)
    {
        var cursor = new ChatCursor
        {
            Id = Guid.NewGuid(),
            SourceAccountId = AccountId,
            CursorKind = ChatCursorKind.Conversation,
            ConversationId = peerKey,
            ConversationLabel = Label(label),
            LastTs = startId?.ToString(CultureInfo.InvariantCulture),
        };
        _cursors[peerKey] = cursor;
        return cursor;
    }

    internal static int LastIdOf(ChatCursor cursor) =>
        int.TryParse(cursor.LastTs, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;

    /// <summary>
    /// Whether a chat may be entered in the current turn: a private chat while one call is left, a group only while all its
    /// <see cref="TelegramDefaults.MaxSearchCallsPerGroupPerPass"/> search calls are left, so a group's search is never cut by the
    /// calls of the pass (a group left out is not polled and keeps its place in the turn of the chats polled longest ago).
    /// </summary>
    /// <param name="entry">The chat</param>
    /// <param name="callLimit">The most chat calls the current turn may have made in all</param>
    internal bool HasCallsFor(TelegramChatEntry entry, int callLimit) =>
        entry.Dialog.Peer.Kind == TelegramPeerKind.User
            ? PeerCalls < callLimit
            : callLimit - PeerCalls >= TelegramDefaults.MaxSearchCallsPerGroupPerPass;

    /// <param name="callLimit">The most chat calls the current turn may have made in all (never above the pass's cap)</param>
    /// <returns>True when one more chat call may be made; it is then counted</returns>
    internal bool TryCall(int callLimit)
    {
        if (Stopped || PeerCalls >= Math.Min(callLimit, TelegramDefaults.MaxPeerCallsPerPass))
        {
            return false;
        }

        PeerCalls++;
        return true;
    }

    internal void Skip(ChatCursor cursor, int messageId, DateTime dateUtc)
    {
        SkippedByRule++;
        ProgressOf(cursor).Add(new TelegramProgressItem(messageId, dateUtc, TelegramProgressKind.Handled));
    }

    /// <summary>
    /// Marks a message slot Telegram returned that holds nothing to hand on (it could not be mapped) as handled, so the cursor can move
    /// over it once everything before it was handled.
    /// </summary>
    internal void PassOver(ChatCursor cursor, int messageId) =>
        ProgressOf(cursor).Add(new TelegramProgressItem(messageId, DateTime.MinValue, TelegramProgressKind.Handled));

    internal void Block(ChatCursor cursor) =>
        ProgressOf(cursor).Add(new TelegramProgressItem(LastIdOf(cursor) + 1, DateTime.MaxValue, TelegramProgressKind.Block));

    /// <param name="cursor">The group's cursor</param>
    /// <param name="oldestFoundId">The oldest mention the search found</param>
    /// <param name="givenUp">How many mentions Telegram counts beyond those found (at most that many are given up)</param>
    internal void GiveUpBelow(ChatCursor cursor, int oldestFoundId, int givenUp)
    {
        GivenUpMentions += Math.Max(0, givenUp);
        if (oldestFoundId - 1 > LastIdOf(cursor))
        {
            ProgressOf(cursor).Add(new TelegramProgressItem(oldestFoundId - 1, DateTime.MinValue, TelegramProgressKind.Handled));
        }
    }

    internal void AddCandidate(ChatCursor cursor, TelegramCandidate candidate)
    {
        ProgressOf(cursor).Add(new TelegramProgressItem(
            candidate.MessageId, candidate.DateUtc, TelegramProgressKind.Candidate, candidate.ExternalId));
        if (_candidates.TryAdd(candidate.ExternalId, candidate) && !IsBacklog(candidate.DateUtc) && !Known.Contains(candidate.ExternalId))
        {
            _newPerChat[candidate.PeerKey] = _newPerChat.GetValueOrDefault(candidate.PeerKey) + 1;
        }
    }

    internal IReadOnlyList<TelegramCandidate> NewCandidatesOf(string peerKey) =>
        _candidates.Values.Where(candidate => candidate.PeerKey == peerKey && !Known.Contains(candidate.ExternalId)).ToList();

    internal void SetContext(string externalId, IReadOnlyList<ChatContextLine> lines)
    {
        if (_candidates.TryGetValue(externalId, out var candidate))
        {
            _candidates[externalId] = candidate with { ContextLines = lines };
        }
    }

    internal void Drop(string peerKey)
    {
        _goneKeys.Add(peerKey);
        if (_cursors.TryGetValue(peerKey, out var cursor))
        {
            _dropped.Add(cursor);
        }
    }

    /// <returns>True when the pass goes on with the next chat (only for a chat that is gone), false when the account stops</returns>
    internal bool Accept(TelegramCallException exception, string? peerKey)
    {
        switch (exception.Kind)
        {
            case TelegramErrorKind.PeerGone when peerKey is not null:
                Drop(peerKey);
                return true;
            case TelegramErrorKind.FloodWait:
                FloodWaitSeconds = exception.RetryAfterSeconds ?? TelegramDefaults.DefaultFloodWaitSeconds;
                Stop(SourceAccountErrors.TelegramFloodWait);
                return false;
            case TelegramErrorKind.SignInRequired:
                SignInRequired = true;
                Stop(SourceAccountErrors.SignInRequired);
                return false;
            case TelegramErrorKind.MethodRefused:
                Stop(SourceAccountErrors.TelegramMethodRefused);
                return false;
            default:
                Stop(SourceAccountErrors.TelegramUnreachable);
                return false;
        }
    }

    internal void StopForTimeLimit() => Stop(SourceAccountErrors.TelegramTimeLimit);

    /// <summary>
    /// Records that the scan of the chat list reached the watermark or the end of the list.
    /// </summary>
    internal void CompleteScan() => ScanComplete = true;

    /// <summary>
    /// Records that the scan of the chat list could not be continued (a page named no dated chat to continue after, or the list stopped
    /// without saying it ended): a warning, the pass goes on and delivers what it read.
    /// </summary>
    internal void ScanIncomplete() => _warning = SourceAccountErrors.TelegramListIncomplete;

    internal (IReadOnlyList<TelegramCandidate> Selected, int SkippedBacklog) Select()
    {
        var all = _candidates.Values.ToList();
        var backlog = all.Where(candidate => IsBacklog(candidate.DateUtc)).ToList();
        var newBacklog = backlog.Where(candidate => !Known.Contains(candidate.ExternalId));
        var takenBacklog = InTurns(newBacklog, newestFirst: true).Take(BacklogBudget).ToList();
        var live = all.Where(candidate => !IsBacklog(candidate.DateUtc)).ToList();
        var takenLive = InTurns(live.Where(candidate => !Known.Contains(candidate.ExternalId)), newestFirst: false)
            .Take(TelegramDefaults.MaxNewMessagesPerPass - takenBacklog.Count)
            .ToList();
        var budgetUsedUp = takenBacklog.Count >= BacklogBudget;
        var handled = new HashSet<string>(StringComparer.Ordinal);
        handled.UnionWith(backlog.Select(candidate => candidate.ExternalId));
        handled.UnionWith(live.Where(candidate => Known.Contains(candidate.ExternalId)).Select(candidate => candidate.ExternalId));
        handled.UnionWith(takenLive.Select(candidate => candidate.ExternalId));
        foreach (var (cursor, items) in _progress)
        {
            foreach (var item in items.OrderBy(item => item.MessageId))
            {
                var isHandled = item.Kind switch
                {
                    TelegramProgressKind.Handled => true,
                    TelegramProgressKind.Candidate => handled.Contains(item.ExternalId!) || (budgetUsedUp && IsBacklog(item.DateUtc)),
                    _ => false,
                };
                if (!isHandled)
                {
                    break;
                }

                cursor.LastTs = Math.Max(LastIdOf(cursor), item.MessageId).ToString(CultureInfo.InvariantCulture);
            }
        }

        var selected = takenBacklog.Concat(takenLive)
            .OrderBy(candidate => candidate.DateUtc)
            .ThenBy(candidate => candidate.PeerKey, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.MessageId)
            .ToList();
        return (selected, backlog.Count(candidate => !Known.Contains(candidate.ExternalId)) - takenBacklog.Count);
    }

    internal bool AllChangedFinished() =>
        _changed.All(key => _goneKeys.Contains(key)
            || (CursorOf(key) is { } cursor && LastIdOf(cursor) >= _chats[key].Dialog.TopMessageId));

    internal void UpdateWatermark()
    {
        if (ScanComplete && !Stopped && AllChangedFinished())
        {
            DialogList.LastActivityUtc = NowUtc;
        }
    }

    internal bool BacklogWalked() => BacklogBudget > 0 && ScanComplete && !Stopped && AllChangedFinished();

    internal List<ChatCursor> Cursors() =>
        _cursors.Values.Where(cursor => !_dropped.Contains(cursor)).Append(DialogList).ToList();

    private static IEnumerable<TelegramCandidate> InTurns(IEnumerable<TelegramCandidate> candidates, bool newestFirst) =>
        ChatTurns.InTurns(
            candidates, candidate => candidate.PeerKey, candidate => (candidate.DateUtc, candidate.MessageId),
            Comparer<(DateTime, int)>.Default, newestFirst);

    private string? LabelOf(TelegramDialog dialog, TelegramDialogPage page)
    {
        if (dialog.FolderId == TelegramDefaults.ArchiveFolderId || dialog.Peer.Kind == TelegramPeerKind.Channel || dialog.Peer.Id <= 0)
        {
            return null;
        }

        if (dialog.Peer.Kind == TelegramPeerKind.User)
        {
            return Users.TryGetValue(dialog.Peer.Id, out var user)
                && !user.IsSelf
                && dialog.Peer.Id != SelfUserId
                && dialog.Peer.Id != TelegramDefaults.ServiceAccountUserId
                && (!user.IsBot || IncludeBots)
                    ? CleanName(user.Name)
                    : null;
        }

        return page.Chats.TryGetValue(TelegramMessageId.PeerKey(dialog.Peer.Kind, dialog.Peer.Id), out var chat) ? CleanName(chat.Title) : null;
    }

    private static bool HasDate(DateTime utc) => utc != DateTime.MinValue;

    internal static string CleanName(string? name) => TextSanitizer.CleanName(name, TelegramDefaults.MaxNameChars);

    private void Stop(string error)
    {
        Stopped = true;
        _stopError ??= error;
    }

    private List<(int Id, int? ReplyToId)> OutgoingOf(string peerKey)
    {
        if (!_outgoing.TryGetValue(peerKey, out var sent))
        {
            sent = [];
            _outgoing[peerKey] = sent;
        }

        return sent;
    }

    private List<TelegramProgressItem> ProgressOf(ChatCursor cursor)
    {
        if (!_progress.TryGetValue(cursor, out var items))
        {
            items = [];
            _progress[cursor] = items;
        }

        return items;
    }

    private static ChatCursor Copy(ChatCursor cursor) => new()
    {
        Id = cursor.Id, SourceAccountId = cursor.SourceAccountId, CursorKind = cursor.CursorKind, ConversationId = cursor.ConversationId,
        ThreadTs = cursor.ThreadTs, ConversationLabel = cursor.ConversationLabel, LastTs = cursor.LastTs,
        LastActivityUtc = cursor.LastActivityUtc, LastPolledUtc = cursor.LastPolledUtc, FollowUntilUtc = cursor.FollowUntilUtc,
    };

    private static string Label(string label) => label.Length <= FieldLimits.NameLength ? label : label[..FieldLimits.NameLength];
}
