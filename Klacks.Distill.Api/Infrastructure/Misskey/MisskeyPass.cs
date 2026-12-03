// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// The state and rules of one read of one Misskey account (D12, D13, D14): the notification list and the chat history, each with its
/// own <see cref="ChatCursorKind.NotificationList"/> row (the notification row with an empty conversation id, the chat row with
/// <see cref="MisskeyDefaults.ChatCursorKey"/>); every other row of the account is kept as it is.
/// <para>Notifications. A later read (a valid stored id W) asks with <c>sinceId = W</c>. Only a first answer of at least two ids in
/// ascending order proves a server that reads oldest first; it is walked on with <c>sinceId</c> = the highest id of the page, and a
/// later page that is not oldest first is not used and ends the walk. Any other first answer (newest first, out of order, a single
/// id) is walked down with <c>sinceId = W</c> and <c>untilId</c> = the lowest id of the page until the server answers an empty
/// page. A page shorter than the limit is never the end; only an empty one is. A first read asks without bounds, then with
/// <c>untilId</c>, until the server answers an empty page or an addressed item is older than the window start. At most
/// <see cref="MisskeyDefaults.MaxListPages"/> pages per pass; an oldest-first walk also stops once
/// <see cref="MisskeyDefaults.MaxNewMessagesPerPass"/> new notes were seen. Every page is sorted by id before use.</para>
/// <para>The addressed notifications are grouped by note (<see cref="MisskeyCandidate"/>, the strongest context wins); a note already
/// known is handled without a message. A later read whose walk covers every id above W (oldest first, or newest first down to the
/// empty page) hands the notes on oldest first, at most the pass cap, and moves W over the contiguous run of handled ids (noise is
/// passed over, the first note not handed on stops it). A newest-first walk that did not reach the empty page within the page limit,
/// and every first read, select by <see cref="NotificationFirstReadRule"/> (newest kept, the rest counted as skipped) and move W to
/// the highest id seen; a first read whose notification walk ended with an error writes no notification cursor, and a later read
/// whose newest-first walk ended with an error hands on nothing and moves nothing.</para>
/// <para>Chat. Asked once, after the notifications, only while the pass was not stopped and the pass cap has room left. A later read
/// (valid chat W) takes the messages of others above W, oldest first, and moves the chat W like the notification W; a first read
/// takes the messages in the window by <see cref="NotificationFirstReadRule"/> with the backlog budget and the cap the notifications
/// left, and moves the chat W to the highest id seen. Any failure of the chat history skips only the chat part: no error, no
/// sign-in flag, the chat row unchanged.</para>
/// <para>A refused token asks for a new sign-in and moves nothing; a rate limit, any other failure and the time limit stop the pass
/// with their error. An item dated after the time of the pass is taken with the time of the pass. The backlog counts as walked only
/// after a first read whose notification walk reached its end without any error of the notification part (a time limit in the chat
/// part does not matter).</para>
/// </summary>
internal sealed class MisskeyPass
{
    private static readonly Comparer<string> IdOrder = Comparer<string>.Create(NotificationCursorRule.CompareIds);

    private static readonly List<NetworkNotificationKind> ContextStrength =
        [NetworkNotificationKind.Mention, NetworkNotificationKind.Reply, NetworkNotificationKind.DirectMessage];

    private readonly Dictionary<string, AddressedNotification> _notifications = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _seen = new(IdOrder);
    private readonly HashSet<string> _handled = new(StringComparer.Ordinal);
    private readonly IReadOnlyList<ChatCursor> _cursors;
    private readonly IReadOnlySet<string> _known;
    private readonly ChatCursor? _chatStored;
    private readonly string? _chatStoredId;
    private IReadOnlyList<string> _lastPage = [];
    private string? _requestedSince;
    private bool? _ascending;
    private bool _endReached;
    private bool _windowReached;
    private bool _walkCut;
    private bool _inChat;
    private string? _listError;
    private List<MisskeyCandidate>? _takenNotes;
    private int _skippedNotes;
    private MisskeyChatPage? _chat;

    /// <param name="account">The account read</param>
    /// <param name="context">Where the notification read starts (the row with the empty conversation id)</param>
    /// <param name="cursors">The account's stored cursors; the chat row is the one with <see cref="MisskeyDefaults.ChatCursorKey"/></param>
    /// <param name="knownExternalIds">External ids already stored for the account</param>
    /// <param name="nowUtc">The time of the pass</param>
    internal MisskeyPass(
        SourceAccount account, NotificationReadContext context, IReadOnlyList<ChatCursor> cursors, IReadOnlySet<string> knownExternalIds,
        DateTime nowUtc)
    {
        Account = account;
        Context = context;
        NowUtc = nowUtc;
        _cursors = cursors;
        _known = knownExternalIds;
        _chatStored = cursors.FirstOrDefault(IsChatRow);
        _chatStoredId = MisskeyId.IsId(_chatStored?.LastTs) ? _chatStored!.LastTs : null;
    }

    internal SourceAccount Account { get; }

    internal NotificationReadContext Context { get; }

    internal DateTime NowUtc { get; }

    internal int PagesRead { get; private set; }

    internal int Dropped { get; private set; }

    internal int Skipped { get; private set; }

    internal bool ChatSkipped { get; private set; }

    internal bool Stopped { get; private set; }

    internal bool SignInRequired { get; private set; }

    internal string? LastError { get; private set; }

    private bool IsLaterRead => !Context.IsFirstRead;

    private bool CoversEverythingAboveStored => IsLaterRead && (_ascending == true || _endReached);

    private bool SelectsAsFirstRead => Context.IsFirstRead || !CoversEverythingAboveStored;

    private bool ListUsable =>
        PagesRead > 0 && !SignInRequired && !(IsLaterRead && !CoversEverythingAboveStored && _listError is not null);

    internal static bool IsNotificationRow(ChatCursor cursor) =>
        cursor.CursorKind == ChatCursorKind.NotificationList && cursor.ConversationId.Length == 0;

    internal static bool IsChatRow(ChatCursor cursor) =>
        cursor.CursorKind == ChatCursorKind.NotificationList
        && string.Equals(cursor.ConversationId, MisskeyDefaults.ChatCursorKey, StringComparison.Ordinal);

    internal bool WantsPage(int page)
    {
        if (Stopped || _walkCut || page >= MisskeyDefaults.MaxListPages)
        {
            return false;
        }

        if (page == 0)
        {
            return true;
        }

        if (_endReached || _lastPage.Count == 0)
        {
            return false;
        }

        if (Context.IsFirstRead)
        {
            return !_windowReached;
        }

        return _ascending != true || FreshNoteCount() < MisskeyDefaults.MaxNewMessagesPerPass;
    }

    internal (string? SinceId, string? UntilId) NextPageBounds()
    {
        (string? SinceId, string? UntilId) bounds = PagesRead == 0
            ? (Context.StoredId, null)
            : Context.IsFirstRead
                ? (null, _lastPage[0])
                : _ascending == true
                    ? (_lastPage[^1], null)
                    : (Context.StoredId, _lastPage[0]);
        _requestedSince = bounds.SinceId;
        return bounds;
    }

    internal bool AcceptPage(NetworkCallResult<MisskeyNotificationPage> result)
    {
        if (result.Kind == NetworkCallKind.Ok && result.Value is { } page)
        {
            Add(page);
            return true;
        }

        switch (result.Kind)
        {
            case NetworkCallKind.SignInRequired:
                SignInRequired = true;
                StopList(SourceAccountErrors.SignInRequired);
                break;
            case NetworkCallKind.RateLimited:
                StopList(SourceAccountErrors.MisskeyRateLimited);
                break;
            default:
                StopList(SourceAccountErrors.MisskeyUnavailable);
                break;
        }

        return false;
    }

    /// <summary>
    /// True when the chat history is to be asked now: the pass was not stopped, the notification part is usable and the pass cap has
    /// room left. From here on a time limit belongs to the chat part.
    /// </summary>
    internal bool StartChat()
    {
        if (Stopped || !ListUsable || MisskeyDefaults.MaxNewMessagesPerPass - TakenNotes().Count <= 0)
        {
            return false;
        }

        _inChat = true;
        return true;
    }

    internal void AcceptChat(NetworkCallResult<MisskeyChatPage> result)
    {
        if (result.Kind != NetworkCallKind.Ok || result.Value is not { } page)
        {
            ChatSkipped = true;
            return;
        }

        Dropped += page.Dropped;
        _chat = page with { Items = page.Items.Select(item => Clamped(item, NowUtc)).ToList() };
    }

    internal void StopForTimeLimit()
    {
        if (!_inChat)
        {
            _listError = SourceAccountErrors.MisskeyTimeLimit;
        }

        Stop(SourceAccountErrors.MisskeyTimeLimit);
    }

    internal ChatFetchResult Unchanged(string? error) => new([], _cursors, error, false, 0);

    internal ChatFetchResult Result()
    {
        if (SignInRequired)
        {
            return new ChatFetchResult([], _cursors, SourceAccountErrors.SignInRequired, true, 0);
        }

        if (!ListUsable)
        {
            return Unchanged(LastError);
        }

        var notes = TakenNotes();
        List<MisskeyCandidate> chat = [];
        ChatCursor? chatRow = null;
        if (_chat is not null)
        {
            (chat, chatRow) = ChatPart(notes);
        }

        var messages = notes.Concat(chat).Select(ToMessage).ToList();
        var walked = Context.IsFirstRead && (_endReached || _windowReached) && _listError is null;
        return new ChatFetchResult(messages, CursorSet(NotificationRow(notes), chatRow), LastError, false, Skipped, walked);
    }

    private static int Rank(NetworkNotificationKind kind) => ContextStrength.IndexOf(kind);

    private static AddressedNotification Clamped(AddressedNotification item, DateTime nowUtc) =>
        item.CreatedUtc > nowUtc ? item with { CreatedUtc = nowUtc } : item;

    private void Add(MisskeyNotificationPage page)
    {
        PagesRead++;
        Dropped += page.Dropped;
        var ids = page.SeenIds.Where(IsAboveStored).ToList();
        var sorted = ids.Order(IdOrder).ToList();
        if (IsLaterRead)
        {
            var inOrder = ids.SequenceEqual(sorted, StringComparer.Ordinal);
            if (PagesRead == 1)
            {
                _ascending = inOrder && ids.Count > 1;
            }
            else if (_ascending == true && !inOrder)
            {
                _walkCut = true;
                return;
            }
        }

        foreach (var id in sorted)
        {
            _seen.Add(id);
        }

        foreach (var item in page.Items.Where(item => IsAboveStored(item.Id)))
        {
            _notifications.TryAdd(item.Id, Clamped(item, NowUtc));
        }

        _lastPage = _ascending == true && _requestedSince is not null && sorted.Count > 0 && IdOrder.Compare(sorted[^1], _requestedSince) <= 0
            ? []
            : sorted;
        _endReached = _endReached || page.RawCount == 0;
        _windowReached = _windowReached || (Context.IsFirstRead && page.Items.Any(item => item.CreatedUtc < Context.WindowStart));
    }

    private bool IsAboveStored(string id) => Context.IsFirstRead || IdOrder.Compare(id, Context.StoredId!) > 0;

    private int FreshNoteCount() =>
        _notifications.Values.Select(item => MisskeyExternalId.ForNote(item.ItemId)).Distinct(StringComparer.Ordinal)
            .Count(externalId => !_known.Contains(externalId));

    private List<MisskeyCandidate> TakenNotes()
    {
        if (_takenNotes is not null)
        {
            return _takenNotes;
        }

        var fresh = Group(_notifications.Values, item => MisskeyExternalId.ForNote(item.ItemId));
        var (taken, skipped) = SelectsAsFirstRead
            ? FirstReadSelection(fresh, Context.BacklogBudget, MisskeyDefaults.MaxNewMessagesPerPass)
            : (fresh.Take(MisskeyDefaults.MaxNewMessagesPerPass).ToList(), 0);
        _skippedNotes = skipped;
        Skipped = skipped;
        _takenNotes = taken;
        foreach (var candidate in taken)
        {
            _handled.Add(candidate.ExternalId);
        }

        return taken;
    }

    private List<MisskeyCandidate> Group(IEnumerable<AddressedNotification> items, Func<AddressedNotification, string> externalIdOf)
    {
        var candidates = items
            .GroupBy(externalIdOf, StringComparer.Ordinal)
            .Select(group => new MisskeyCandidate(
                group.Key,
                group.OrderByDescending(item => Rank(item.Kind)).ThenByDescending(item => item.Id, IdOrder).First(),
                group.Select(item => item.Id).Order(IdOrder).ToList()))
            .OrderBy(candidate => candidate.ItemIds[0], IdOrder)
            .ToList();
        foreach (var known in candidates.Where(candidate => _known.Contains(candidate.ExternalId)))
        {
            _handled.Add(known.ExternalId);
        }

        return candidates.Where(candidate => !_known.Contains(candidate.ExternalId)).ToList();
    }

    private (List<MisskeyCandidate> Taken, int Skipped) FirstReadSelection(List<MisskeyCandidate> fresh, int backlogBudget, int cap)
    {
        var byKey = fresh.ToDictionary(candidate => candidate.ItemIds[^1], StringComparer.Ordinal);
        var (taken, skipped) = NotificationFirstReadRule.Select(
            fresh.Select(candidate => candidate.Lead with { Id = candidate.ItemIds[^1] }).OrderBy(item => item.Id, IdOrder).ToList(),
            windowStart: Context.WindowStart,
            boundary: Context.Boundary,
            backlogBudget: backlogBudget,
            cap: cap,
            idOrder: IdOrder);
        return (taken.Select(item => byKey[item.Id]).ToList(), skipped);
    }

    private (List<MisskeyCandidate> Taken, ChatCursor Row) ChatPart(List<MisskeyCandidate> notes)
    {
        var page = _chat!;
        var isFirstRead = _chatStoredId is null;
        var cap = MisskeyDefaults.MaxNewMessagesPerPass - notes.Count;
        var items = page.Items.Where(item => isFirstRead || IdOrder.Compare(item.Id, _chatStoredId!) > 0)
            .DistinctBy(item => item.Id, StringComparer.Ordinal);
        var fresh = Group(items, item => MisskeyExternalId.ForChat(item.Id));
        List<MisskeyCandidate> taken;
        if (isFirstRead)
        {
            var budget = Math.Max(0, Context.BacklogBudget - notes.Count(candidate => candidate.Lead.CreatedUtc < Context.Boundary));
            (taken, var skipped) = FirstReadSelection(fresh, budget, cap);
            Skipped = _skippedNotes + skipped;
        }
        else
        {
            taken = fresh.Take(cap).ToList();
        }

        foreach (var candidate in taken)
        {
            _handled.Add(candidate.ExternalId);
        }

        var seen = page.SeenIds.Where(id => isFirstRead || IdOrder.Compare(id, _chatStoredId!) > 0).Distinct(StringComparer.Ordinal)
            .Order(IdOrder).ToList();
        var byId = page.Items.DistinctBy(item => item.Id, StringComparer.Ordinal).ToDictionary(item => item.Id, StringComparer.Ordinal);
        var lastId = isFirstRead ? seen.LastOrDefault() : LastHandled(seen, id => byId.TryGetValue(id, out var item) ? MisskeyExternalId.ForChat(item.Id) : null);
        var created = CreatedAtOrBefore(byId.Values, lastId);
        return (taken, NotificationCursorRule.Advance(
            _chatStored, Account.Id, lastId, created ?? _chatStored?.LastActivityUtc, NowUtc, MisskeyId.IsId, MisskeyDefaults.ChatCursorKey));
    }

    private ChatCursor? NotificationRow(List<MisskeyCandidate> notes)
    {
        if (Context.IsFirstRead && _listError is not null)
        {
            return null;
        }

        var lastId = SelectsAsFirstRead
            ? (_seen.Count == 0 ? null : _seen.Max)
            : LastHandled(_seen, id => _notifications.TryGetValue(id, out var item) ? MisskeyExternalId.ForNote(item.ItemId) : null);
        var created = CreatedAtOrBefore(_notifications.Values, lastId);
        return NotificationCursorRule.Advance(
            Context.Stored, Account.Id, lastId, created ?? Context.Stored?.LastActivityUtc, NowUtc, MisskeyId.IsId);
    }

    private string? LastHandled(IEnumerable<string> idsOldestFirst, Func<string, string?> externalIdOf)
    {
        string? last = null;
        foreach (var id in idsOldestFirst)
        {
            if (externalIdOf(id) is { } externalId && !_handled.Contains(externalId))
            {
                break;
            }

            last = id;
        }

        return last;
    }

    private static DateTime? CreatedAtOrBefore(IEnumerable<AddressedNotification> items, string? lastId) =>
        lastId is null
            ? null
            : items.Where(item => IdOrder.Compare(item.Id, lastId) <= 0).OrderByDescending(item => item.Id, IdOrder).FirstOrDefault()?.CreatedUtc;

    private IReadOnlyList<ChatCursor> CursorSet(ChatCursor? notificationRow, ChatCursor? chatRow) =>
        _cursors
            .Where(cursor => !(notificationRow is not null && IsNotificationRow(cursor)) && !(chatRow is not null && IsChatRow(cursor)))
            .Concat(notificationRow is null ? [] : [notificationRow])
            .Concat(chatRow is null ? [] : [chatRow])
            .ToList();

    private SourceMessage ToMessage(MisskeyCandidate candidate) =>
        NotificationMessageMapper.ToMessage(
            candidate.Lead, MessagePlatform.Misskey, candidate.ExternalId, string.Empty, Context.ReadMode, Context.Boundary);

    private void StopList(string error)
    {
        _listError = error;
        Stop(error);
    }

    private void Stop(string error)
    {
        Stopped = true;
        LastError = error;
    }
}
