// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// The state and rules of one read of one Discourse account (D14). The forum lists notifications newest first, so the pass walks pages
/// from offset 0. A later read (a stored notification id W) keeps the notifications above W and asks the next page only while the last
/// one was full and held only ids above W, at most <see cref="DiscourseDefaults.MaxListPages"/> pages; it has reached W when a page held
/// an id at or below W or was short. A first read asks pages until an item is older than the window start, a page is short, or three
/// pages were read. The addressed notifications are grouped by post (<see cref="DiscourseCandidate"/>, the strongest context wins); a
/// notification whose post the owner wrote himself is noise, and a post already known is handled without a request. A later read that
/// reached W hands the posts on oldest first and moves W over the contiguous run of handled notification ids (a post that failed stops
/// it, so nothing unread is passed over); a later read that did not reach W within three pages, and every first read, select by
/// <see cref="NotificationFirstReadRule"/> (newest kept up to the pass cap, the rest counted as skipped) and move W to the highest id
/// seen, but a first read that ended with any error writes no cursor. A post is fetched only when the read mode needs its text; a 404
/// is noise; a refused key asks for a new sign-in and moves nothing; a 403 of another kind, a rate limit, any other failure or the time
/// limit stops the pass with its error. At most <see cref="DiscourseDefaults.MaxNewMessagesPerPass"/> messages and
/// <see cref="DiscourseDefaults.MaxPostFetchesPerPass"/> post requests per pass; the rest waits for the next pass. A notification the
/// forum dates after the time of the pass is taken with the time of the pass.
/// </summary>
internal sealed class DiscoursePass
{
    private static readonly Comparer<string> IdOrder = Comparer<string>.Create(NotificationCursorRule.CompareIds);

    private static readonly List<NetworkNotificationKind> ContextStrength =
        [NetworkNotificationKind.Mention, NetworkNotificationKind.Reply, NetworkNotificationKind.DirectMessage];

    private readonly Dictionary<string, DiscourseNotification> _items = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _seen = new(IdOrder);
    private readonly HashSet<string> _handledPosts = new(StringComparer.Ordinal);
    private readonly List<SourceMessage> _messages = [];
    private readonly IReadOnlyList<ChatCursor> _cursors;
    private readonly IReadOnlySet<string> _known;
    private bool _lastPageFull;
    private bool _lastPageAllNew;
    private int _fetches;
    private int _skipped;

    /// <param name="account">The account read</param>
    /// <param name="mode">The mode the pass was given</param>
    /// <param name="cursors">The account's stored cursors</param>
    /// <param name="knownExternalIds">Post ids already stored for the account</param>
    /// <param name="nowUtc">The time of the pass</param>
    internal DiscoursePass(
        SourceAccount account, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors, IReadOnlySet<string> knownExternalIds, DateTime nowUtc)
    {
        Account = account;
        NowUtc = nowUtc;
        _cursors = cursors;
        _known = knownExternalIds;
        Context = NotificationReadContext.Create(account, mode, cursors, nowUtc, DiscourseId.IsId);
    }

    internal SourceAccount Account { get; }

    internal NotificationReadContext Context { get; }

    internal DateTime NowUtc { get; }

    internal NotificationReadMode ReadMode => Context.ReadMode;

    internal int PagesRead { get; private set; }

    internal int Dropped { get; private set; }

    internal int Skipped => _skipped;

    internal bool Stopped { get; private set; }

    internal bool SignInRequired { get; private set; }

    internal string? LastError { get; private set; }

    internal bool Full => _messages.Count >= DiscourseDefaults.MaxNewMessagesPerPass || _fetches >= DiscourseDefaults.MaxPostFetchesPerPass;

    private bool ReachedStored { get; set; }

    private bool WalkEnded { get; set; }

    private bool SelectsAsFirstRead => Context.IsFirstRead || !ReachedStored;

    internal bool WantsPage(int page) =>
        !Stopped
        && page < DiscourseDefaults.MaxListPages
        && (page == 0 || (_lastPageFull && (Context.IsFirstRead ? !WalkEnded : _lastPageAllNew)));

    internal bool AcceptPage(NetworkCallResult<DiscourseNotificationPage> result)
    {
        switch (result.Kind)
        {
            case NetworkCallKind.Ok when result.Value is { } page:
                Add(page);
                return true;
            default:
                return StopFor(result.Kind);
        }
    }

    /// <summary>
    /// True when the notification walk gives a usable set of candidates: a later read that stopped with an error before it reached its
    /// stored id, and a pass that read no page, give none (nothing is handed on, nothing moves).
    /// </summary>
    internal bool ListUsable => PagesRead > 0 && !SignInRequired && !(Stopped && !Context.IsFirstRead && !ReachedStored);

    internal IReadOnlyList<DiscourseCandidate> Candidates()
    {
        var fresh = _items.Values
            .Where(item => SelectsAsFirstRead || IdOrder.Compare(item.Id, Context.StoredId!) > 0)
            .Where(item => !IsOwn(item.OriginalUserName))
            .GroupBy(item => item.PostId, StringComparer.Ordinal)
            .Select(group => new DiscourseCandidate(
                group.Key,
                group.OrderByDescending(item => Rank(item.Kind)).ThenByDescending(item => item.Id, IdOrder).First(),
                group.Select(item => item.Id).OrderBy(id => id, IdOrder).ToList()))
            .OrderBy(candidate => candidate.NotificationIds[0], IdOrder)
            .ToList();
        foreach (var known in fresh.Where(candidate => _known.Contains(candidate.PostId)))
        {
            _handledPosts.Add(known.PostId);
        }

        fresh = fresh.Where(candidate => !_known.Contains(candidate.PostId)).ToList();
        if (!SelectsAsFirstRead)
        {
            return fresh;
        }

        var byKey = fresh.ToDictionary(candidate => candidate.NotificationIds[^1], StringComparer.Ordinal);
        var (taken, skipped) = NotificationFirstReadRule.Select(
            fresh.Select(AsNotification).OrderBy(item => item.Id, IdOrder).ToList(),
            windowStart: Context.WindowStart,
            boundary: Context.Boundary,
            backlogBudget: Context.BacklogBudget,
            cap: DiscourseDefaults.MaxNewMessagesPerPass,
            idOrder: IdOrder);
        _skipped = skipped;
        return taken.Select(item => byKey[item.Id]).ToList();
    }

    internal void TakeWithoutText(DiscourseCandidate candidate)
    {
        _messages.Add(MessageOf(candidate, candidate.Lead.OriginalUserName, string.Empty));
        _handledPosts.Add(candidate.PostId);
    }

    internal bool AcceptPost(DiscourseCandidate candidate, NetworkCallResult<DiscoursePost> result)
    {
        _fetches++;
        switch (result.Kind)
        {
            case NetworkCallKind.Ok when result.Value is { } post:
                if (!IsOwn(post.UserName))
                {
                    var sender = post.UserName.Length > 0 ? post.UserName : candidate.Lead.OriginalUserName;
                    _messages.Add(MessageOf(
                        candidate, sender, TextSanitizer.Clean(post.Raw, DiscourseDefaults.MaxBodyChars, allowLineBreaks: true)));
                }

                _handledPosts.Add(candidate.PostId);
                return true;
            case NetworkCallKind.Gone:
                _handledPosts.Add(candidate.PostId);
                return true;
            default:
                return StopFor(result.Kind);
        }
    }

    internal void StopForTimeLimit() => Stop(SourceAccountErrors.DiscourseTimeLimit);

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

        var cursors = SelectsAsFirstRead ? FirstReadCursors() : LaterReadCursors();
        return new ChatFetchResult(
            _messages, cursors, LastError, false, _skipped, Context.IsFirstRead && WalkEnded && LastError is null);
    }

    private static int Rank(NetworkNotificationKind kind) => ContextStrength.IndexOf(kind);

    private IReadOnlyList<ChatCursor> FirstReadCursors()
    {
        if (LastError is not null)
        {
            return _cursors;
        }

        var newest = _seen.Count == 0 ? null : _seen.Max;
        var created = _items.Values.Where(item => newest is not null && IdOrder.Compare(item.Id, newest) <= 0)
            .OrderByDescending(item => item.Id, IdOrder).FirstOrDefault()?.CreatedUtc;
        return Advance(newest, created);
    }

    private IReadOnlyList<ChatCursor> LaterReadCursors()
    {
        string? last = null;
        foreach (var id in _seen.Where(id => IdOrder.Compare(id, Context.StoredId!) > 0))
        {
            if (_items.TryGetValue(id, out var item) && !IsOwn(item.OriginalUserName) && !_handledPosts.Contains(item.PostId))
            {
                break;
            }

            last = id;
        }

        var created = last is null
            ? null
            : _items.Values.Where(item => IdOrder.Compare(item.Id, last) <= 0 && IdOrder.Compare(item.Id, Context.StoredId!) > 0)
                .OrderByDescending(item => item.Id, IdOrder).FirstOrDefault()?.CreatedUtc;
        return Advance(last, created);
    }

    private IReadOnlyList<ChatCursor> Advance(string? lastId, DateTime? createdUtc) =>
        _cursors
            .Where(cursor => cursor.CursorKind != ChatCursorKind.NotificationList)
            .Append(NotificationCursorRule.Advance(
                Context.Stored, Account.Id, lastId, createdUtc ?? Context.Stored?.LastActivityUtc, NowUtc, DiscourseId.IsId))
            .ToList();

    private void Add(DiscourseNotificationPage page)
    {
        PagesRead++;
        Dropped += page.Dropped;
        foreach (var id in page.SeenIds)
        {
            _seen.Add(id);
        }

        foreach (var item in page.Items)
        {
            _items.TryAdd(item.Id, item.CreatedUtc > NowUtc ? item with { CreatedUtc = NowUtc } : item);
        }

        _lastPageFull = page.Full;
        if (Context.IsFirstRead)
        {
            WalkEnded = !page.Full || page.Items.Any(item => item.CreatedUtc < Context.WindowStart);
            return;
        }

        _lastPageAllNew = page.SeenIds.All(id => IdOrder.Compare(id, Context.StoredId!) > 0);
        ReachedStored = ReachedStored || !page.Full || !_lastPageAllNew;
    }

    private AddressedNotification AsNotification(DiscourseCandidate candidate) =>
        new(candidate.NotificationIds[^1], candidate.PostId, candidate.Lead.Kind, string.Empty, string.Empty, string.Empty,
            candidate.Lead.CreatedUtc, false, null);

    private SourceMessage MessageOf(DiscourseCandidate candidate, string sender, string text) =>
        NotificationMessageMapper.ToMessage(
            new AddressedNotification(
                candidate.Lead.Id, candidate.PostId, candidate.Lead.Kind, sender, sender, text, candidate.Lead.CreatedUtc, false, null),
            MessagePlatform.Discourse,
            candidate.PostId,
            candidate.Lead.TopicTitle,
            ReadMode,
            Context.Boundary);

    private bool IsOwn(string? userName) =>
        !string.IsNullOrEmpty(userName) && string.Equals(userName, Account.UserName, StringComparison.OrdinalIgnoreCase);

    private bool StopFor(NetworkCallKind kind)
    {
        switch (kind)
        {
            case NetworkCallKind.SignInRequired:
                SignInRequired = true;
                Stop(SourceAccountErrors.SignInRequired);
                break;
            case NetworkCallKind.RateLimited:
                Stop(SourceAccountErrors.DiscourseRateLimited);
                break;
            default:
                Stop(SourceAccountErrors.DiscourseUnavailable);
                break;
        }

        return false;
    }

    private void Stop(string error)
    {
        Stopped = true;
        LastError = error;
    }
}
