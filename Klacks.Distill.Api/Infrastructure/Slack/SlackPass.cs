// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// The state of one read of one Slack account: the cursors (changed in place, new ones added, dropped ones left out of the result),
/// the candidates found by the steps (one per external id; the stronger context wins: direct message, group message, mention, thread
/// reply), what each cursor met, the call budgets, the count of messages skipped for a malformed id, whether names can still be asked
/// for, and the account's state. The account's backlog (<see cref="ChatBacklog"/>) decides the window: while backlog budget remains,
/// it starts seven days before the boundary; once the budget is used or the backlog closed (by a full walk, or by time seven days
/// after the boundary), it starts at the boundary. The reading window never starts before the retention floor, so every cursor, search
/// window and thread start is lifted to it and no message older than the retention is asked for. No cursor
/// starts or stays before the window (a stored one is moved up to it, because everything before it counts as handled). A cursor
/// created in this pass may be moved back to an earlier start within the window (<see cref="StartNoLaterThan"/>); a stored cursor never
/// is. <see cref="Select"/> takes the backlog candidates (at or before the boundary, not yet stored) up to the remaining budget, then
/// the later ones not yet stored up to the per-pass cap (a stored one takes no place and counts as handled), both in turns across conversations: each turn takes the next candidate of every conversation
/// that has one (backlog newest first, later ones oldest first inside a conversation; within a turn by the time of that candidate in
/// the same direction, then by conversation id), so one busy conversation never keeps the others out; it moves every cursor over its unbroken run of handled items
/// (decision D15): every backlog candidate counts as handled (taken or beyond the budget), a later one only when taken. An item put
/// back with <see cref="Defer"/> (a mention beyond the per-pass call cap or after a stop, or, with the bot switch off, a message that
/// carries a bot id from a user whose <c>is_bot</c> no lookup could give) is not handled in this pass, so its cursor
/// stays in front of it and a later pass finds it again; a deferred backlog item counts as handled once the budget is used up.
/// The owner's own messages the steps see (<see cref="NoteOwnMessage"/>) are kept, without text, for the answered flag (feature F37).
/// </summary>
internal sealed class SlackPass
{
    private const int SearchErrorRank = 1;
    private const int ScopeErrorRank = 2;
    private const int StopErrorRank = 3;
    private const char KeySeparator = '|';

    private readonly Dictionary<string, ChatCursor> _cursors = new(StringComparer.Ordinal);
    private readonly HashSet<ChatCursor> _dropped = [];
    private readonly HashSet<ChatCursor> _created = [];
    private readonly Dictionary<ChatCursor, List<SlackProgressItem>> _progress = [];
    private readonly Dictionary<string, SlackCandidate> _candidates = new(StringComparer.Ordinal);
    private int _errorRank;

    internal SlackPass(
        SourceAccount account, string token, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, DateTime nowUtc)
    {
        Account = account;
        Token = token;
        Mode = mode;
        Known = knownExternalIds;
        AiExcluded = aiExcludedExternalIds;
        NowUtc = nowUtc;
        var boundary = ChatBacklog.BoundaryOf(account, nowUtc);
        BoundaryTs = SlackTimestamp.FromUtc(boundary);
        BacklogBudget = ChatBacklog.Remaining(account, nowUtc);
        var floorUtc = RetentionFloor.Of(nowUtc, PipelineDefaults.NoteRetentionDays);
        var windowStart = BacklogBudget > 0 ? ChatBacklog.WindowStart(boundary) : boundary;
        WindowStartTs = SlackTimestamp.FromUtc(RetentionFloor.NoEarlierThan(windowStart, floorUtc));
        FloorTs = SlackTimestamp.FromUtc(floorUtc);
        foreach (var cursor in cursors)
        {
            cursor.LastTs = NotBeforeWindow(cursor.LastTs);
            _cursors[KeyOf(cursor.CursorKind, cursor.ConversationId, cursor.ThreadTs)] = cursor;
        }
    }

    internal SourceAccount Account { get; }

    internal string Token { get; }

    internal SourceProcessingMode Mode { get; }

    internal IReadOnlySet<string> Known { get; }

    internal IReadOnlySet<string> AiExcluded { get; }

    internal DateTime NowUtc { get; }

    internal string BoundaryTs { get; }

    internal int BacklogBudget { get; }

    internal string WindowStartTs { get; }

    /// <summary>
    /// The retention floor as a Slack timestamp: no message at or before it is taken or used as context.
    /// </summary>
    internal string FloorTs { get; }

    internal bool BacklogLeftUnread { get; set; }

    internal string SelfUserId => Account.ExternalUserId ?? string.Empty;

    internal bool WithText => Mode == SourceProcessingMode.Distill;

    internal bool WithPreview => Mode == SourceProcessingMode.NotifyOnly && Account.NotifyPreviewEnabled;

    internal bool IncludeBots => Account.IncludeBotMessages;

    internal HashSet<string> DirectConversationIds { get; } = new(StringComparer.Ordinal);

    internal Dictionary<string, SlackUserInfo?> UsersOfThisPass { get; } = new(StringComparer.Ordinal);

    internal int ConversationCalls { get; set; }

    internal int DiscoveryCalls { get; set; }

    internal int MentionCalls { get; set; }

    internal int MalformedSkipped { get; set; }

    internal bool NamesUnavailable { get; set; }

    internal HashSet<string> FailedLookups { get; } = new(StringComparer.Ordinal);

    internal int HeldBack { get; set; }

    internal int DecidedByBotId { get; set; }

    internal List<SlackOwnMessage> OwnMessages { get; } = [];

    internal bool Stopped { get; private set; }

    internal bool SignInRequired { get; private set; }

    internal bool SearchDisabled { get; private set; }

    internal string? LastError { get; private set; }

    internal List<ChatCursor> CursorsOf(ChatCursorKind kind) =>
        _cursors.Values.Where(cursor => cursor.CursorKind == kind && !_dropped.Contains(cursor)).ToList();

    internal List<ChatCursor> Cursors() => _cursors.Values.Where(cursor => !_dropped.Contains(cursor)).ToList();

    internal ChatCursor EnsureCursor(ChatCursorKind kind, string conversationId, string threadTs, string label, string? startTs)
    {
        var key = KeyOf(kind, conversationId, threadTs);
        if (_cursors.TryGetValue(key, out var existing))
        {
            _dropped.Remove(existing);
            return existing;
        }

        var cursor = new ChatCursor
        {
            Id = Guid.NewGuid(),
            SourceAccountId = Account.Id,
            CursorKind = kind,
            ConversationId = conversationId,
            ThreadTs = threadTs,
            ConversationLabel = Label(label),
            LastTs = NotBeforeWindow(startTs),
        };
        _cursors[key] = cursor;
        _created.Add(cursor);
        return cursor;
    }

    internal void StartNoLaterThan(ChatCursor cursor, string ts)
    {
        if (_created.Contains(cursor) && (cursor.LastTs is null || SlackTimestamp.Compare(ts, cursor.LastTs) < 0))
        {
            cursor.LastTs = NotBeforeWindow(ts);
        }
    }

    /// <summary>
    /// Keeps a message the owner wrote (only its conversation, timestamp and thread), for the answered flag.
    /// </summary>
    internal void NoteOwnMessage(string conversationId, string ts, string? threadTs) =>
        OwnMessages.Add(new SlackOwnMessage(conversationId, ts, threadTs ?? ts));

    internal bool IsBacklog(string ts) => !SlackTimestamp.IsNewer(ts, BoundaryTs);

    internal void Drop(ChatCursor cursor) => _dropped.Add(cursor);

    internal void Skip(ChatCursor cursor, string ts) => ProgressOf(cursor).Add(new SlackProgressItem(ts, null));

    internal void Defer(ChatCursor cursor, string ts, string externalId)
    {
        BacklogLeftUnread = true;
        ProgressOf(cursor).Add(new SlackProgressItem(ts, externalId));
    }

    internal void AddCandidate(ChatCursor cursor, SlackCandidate candidate)
    {
        ProgressOf(cursor).Add(new SlackProgressItem(candidate.Ts, candidate.ExternalId));
        if (_candidates.TryGetValue(candidate.ExternalId, out var existing) && Strength(existing.Context) <= Strength(candidate.Context))
        {
            return;
        }

        _candidates[candidate.ExternalId] = candidate;
    }

    internal bool Accept<T>(SlackCallResult<T> result, bool search)
    {
        switch (result.Kind)
        {
            case SlackCallKind.Ok:
                return result.IsOk;
            case SlackCallKind.SignInRequired:
                SignInRequired = true;
                Stopped = true;
                Raise(SourceAccountErrors.SignInRequired, StopErrorRank);
                return false;
            case SlackCallKind.RateLimited:
                Stopped = true;
                Raise(SourceAccountErrors.SlackRateLimited, StopErrorRank);
                return false;
            case SlackCallKind.MissingScope when search:
            case SlackCallKind.SearchUnavailable:
                SearchDisabled = true;
                Raise(SourceAccountErrors.SlackSearchUnavailable, SearchErrorRank);
                return false;
            case SlackCallKind.MissingScope:
                Raise(SourceAccountErrors.SlackMissingScope, ScopeErrorRank);
                return false;
            case SlackCallKind.ConversationGone:
                return false;
            default:
                Stopped = true;
                Raise(SourceAccountErrors.SlackUnavailable, StopErrorRank);
                return false;
        }
    }

    internal void StopForTimeLimit()
    {
        Stopped = true;
        Raise(SourceAccountErrors.SlackRateLimited, StopErrorRank);
    }

    internal (IReadOnlyList<SlackCandidate> Selected, int SkippedBacklog) Select()
    {
        var all = _candidates.Values.ToList();
        var backlog = all.Where(candidate => IsBacklog(candidate.Ts)).ToList();
        var newBacklog = backlog.Where(candidate => !Known.Contains(candidate.ExternalId)).ToList();
        var takenBacklog = InTurns(newBacklog, newestFirst: true).Take(BacklogBudget).ToList();
        var later = all.Where(candidate => !IsBacklog(candidate.Ts)).ToList();
        var live = InTurns(later.Where(candidate => !Known.Contains(candidate.ExternalId)), newestFirst: false)
            .Take(SlackDefaults.MaxNewMessagesPerPass - takenBacklog.Count)
            .ToList();
        var budgetUsedUp = takenBacklog.Count >= BacklogBudget;
        var handled = new HashSet<string>(StringComparer.Ordinal);
        handled.UnionWith(backlog.Select(candidate => candidate.ExternalId));
        handled.UnionWith(later.Where(candidate => Known.Contains(candidate.ExternalId)).Select(candidate => candidate.ExternalId));
        handled.UnionWith(live.Select(candidate => candidate.ExternalId));
        foreach (var (cursor, items) in _progress)
        {
            foreach (var item in items.OrderBy(item => item.Ts, SlackTimestamp.Comparer))
            {
                var isHandled = item.ExternalId is null || handled.Contains(item.ExternalId) || (budgetUsedUp && IsBacklog(item.Ts));
                if (!isHandled)
                {
                    break;
                }

                cursor.LastTs = SlackTimestamp.Newer(cursor.LastTs, item.Ts);
            }
        }

        var selected = takenBacklog.Concat(live).OrderBy(candidate => candidate.Ts, SlackTimestamp.Comparer).ToList();
        return (selected, newBacklog.Count - takenBacklog.Count);
    }

    /// <summary>
    /// True when this read has walked every step's part of the backlog window: nothing was stopped, deferred or capped, search
    /// worked, and every listed direct conversation and every followed thread has been read at least once.
    /// </summary>
    internal bool BacklogWalked() =>
        BacklogBudget > 0
        && !Stopped
        && !SearchDisabled
        && !BacklogLeftUnread
        && CursorsOf(ChatCursorKind.Conversation).Where(cursor => DirectConversationIds.Contains(cursor.ConversationId))
            .All(cursor => cursor.LastPolledUtc is not null)
        && CursorsOf(ChatCursorKind.Thread).All(cursor => cursor.LastPolledUtc is not null);

    private static IEnumerable<SlackCandidate> InTurns(IEnumerable<SlackCandidate> candidates, bool newestFirst) =>
        ChatTurns.InTurns(candidates, candidate => candidate.ConversationId, candidate => candidate.Ts, SlackTimestamp.Comparer, newestFirst);

    private string? NotBeforeWindow(string? ts) =>
        ts is not null && SlackTimestamp.Compare(ts, WindowStartTs) < 0 ? WindowStartTs : ts;

    internal static string Label(string label) => label.Length <= FieldLimits.NameLength ? label : label[..FieldLimits.NameLength];

    private List<SlackProgressItem> ProgressOf(ChatCursor cursor)
    {
        if (!_progress.TryGetValue(cursor, out var items))
        {
            items = [];
            _progress[cursor] = items;
        }

        return items;
    }

    private void Raise(string error, int rank)
    {
        if (rank > _errorRank)
        {
            _errorRank = rank;
            LastError = error;
        }
    }

    private static int Strength(ChatContext context) => context switch
    {
        ChatContext.DirectMessage => 0,
        ChatContext.GroupMessage => 1,
        ChatContext.Mention => 2,
        _ => 3,
    };

    private static string KeyOf(ChatCursorKind kind, string conversationId, string threadTs) =>
        $"{(int)kind}{KeySeparator}{conversationId}{KeySeparator}{threadTs}";
}
