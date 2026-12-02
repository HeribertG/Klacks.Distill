// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// The state of one read of one Hacker News account. It starts from the notification-list cursor row, whose last timestamp is the
/// watermark: the highest reply id handled (none or an invalid one: a first read). The own-item walk takes the owner's own stories,
/// comments and polls newest id first, at most <see cref="HackerNewsDefaults.MaxWatchedItems"/>, created within
/// <see cref="HackerNewsDefaults.WatchDays"/> days (never before the retention floor); it stops at the first own item older than that,
/// and after <see cref="HackerNewsDefaults.MaxOwnItemFetches"/> requests, every request counted (deleted items, jobs, poll options and
/// items of another author are skipped but counted). Only a complete walk lets replies be read. The reply candidates are the kids of
/// the watched items: on a first read newest first, on a later read only ids above the watermark, oldest first. A known external id is
/// handled without a request; every fetched kid is handled (a reply, noise or gone) unless the request failed, which stops the pass.
/// A later read stops at <see cref="HackerNewsDefaults.MaxReplyFetchesPerPass"/> requests or
/// <see cref="HackerNewsDefaults.MaxNewMessagesPerPass"/> replies and moves the watermark to the last handled id, a contiguous prefix,
/// so nothing unread is passed over. A first read stops at the request budget, at a reply older than the window start (the walk
/// ended) or when the candidates are exhausted (the walk ended); its selection is <see cref="NotificationFirstReadRule"/> and its
/// watermark the highest id of a reply it handled or an own item it fetched (never an id it only saw in the user record), so later
/// replies (larger ids) are still above it. A first read that ended with an error (a failure or the time limit) hands out its
/// selection but writes no cursor, so the next pass is again a first read. A reply the API dates after the pass is taken with the
/// time of the pass. A live reply dropped because its author name has no valid shape is counted in <see cref="NameDropped"/>. Its
/// string form shows no id, name or text.
/// </summary>
internal sealed class HackerNewsPass
{
    private static readonly Comparer<string> IdOrder = Comparer<string>.Create(NotificationCursorRule.CompareIds);

    private static readonly IReadOnlySet<string> WatchedTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        HackerNewsApiConstants.StoryType,
        HackerNewsApiConstants.CommentType,
        HackerNewsApiConstants.PollType,
    };

    private static readonly IReadOnlySet<string> TitledTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        HackerNewsApiConstants.StoryType,
        HackerNewsApiConstants.PollType,
    };

    private readonly IReadOnlyList<ChatCursor> _cursors;
    private readonly IReadOnlySet<string> _known;
    private readonly string _ownUserName;
    private readonly List<string> _submitted = [];
    private readonly List<HackerNewsItem> _watched = [];
    private readonly List<string> _fetchedOwn = [];
    private readonly List<(AddressedNotification Reply, HackerNewsItem Parent)> _fresh = [];
    private readonly List<string> _handled = [];
    private int _ownFetches;
    private int _replyFetches;
    private bool _walkEnded;
    private bool _candidatesExhausted;

    internal HackerNewsPass(
        SourceAccount account, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors, IReadOnlySet<string> knownExternalIds,
        DateTime nowUtc)
    {
        Account = account;
        NowUtc = nowUtc;
        _cursors = cursors;
        _known = knownExternalIds;
        _ownUserName = account.ExternalUserId ?? string.Empty;
        Context = NotificationReadContext.Create(account, mode, cursors, nowUtc, HackerNewsId.IsItemId);
        WatchStart = RetentionFloor.NoEarlierThan(
            nowUtc.AddDays(-HackerNewsDefaults.WatchDays), RetentionFloor.Of(nowUtc, PipelineDefaults.NoteRetentionDays));
    }

    internal NotificationReadContext Context { get; }

    internal SourceAccount Account { get; }

    internal DateTime NowUtc { get; }

    internal ChatCursor? Stored => Context.Stored;

    internal string? StoredId => Context.StoredId;

    internal bool IsFirstRead => Context.IsFirstRead;

    internal DateTime Boundary => Context.Boundary;

    internal int BacklogBudget => Context.BacklogBudget;

    internal DateTime WindowStart => Context.WindowStart;

    internal DateTime WatchStart { get; }

    internal NotificationReadMode ReadMode => Context.ReadMode;

    internal bool WatchComplete { get; private set; }

    internal string? LastError { get; private set; }

    internal int NameDropped { get; private set; }

    internal bool Full =>
        _replyFetches >= HackerNewsDefaults.MaxReplyFetchesPerPass
        || (!IsFirstRead && _fresh.Count >= HackerNewsDefaults.MaxNewMessagesPerPass);

    internal bool AcceptUser(NetworkCallResult<HackerNewsUser> call)
    {
        if (call.Kind == NetworkCallKind.Ok && call.Value is { } user)
        {
            _submitted.AddRange(user.Submitted);
            return true;
        }

        LastError = call.Kind == NetworkCallKind.Gone
            ? SourceAccountErrors.HackerNewsUserGone
            : SourceAccountErrors.HackerNewsUnavailable;
        return false;
    }

    internal IEnumerable<string> OwnItemCandidates()
    {
        foreach (var id in _submitted.Distinct(StringComparer.Ordinal).OrderByDescending(id => id, IdOrder))
        {
            if (WatchComplete
                || _ownFetches >= HackerNewsDefaults.MaxOwnItemFetches
                || _watched.Count >= HackerNewsDefaults.MaxWatchedItems)
            {
                break;
            }

            yield return id;
        }

        WatchComplete = LastError is null;
    }

    internal bool AcceptOwnItem(NetworkCallResult<HackerNewsItem> call)
    {
        _ownFetches++;
        if (call.Kind == NetworkCallKind.Gone)
        {
            return true;
        }

        if (call.Kind != NetworkCallKind.Ok || call.Value is not { } item)
        {
            LastError = SourceAccountErrors.HackerNewsUnavailable;
            return false;
        }

        _fetchedOwn.Add(item.Id);
        if (item.CreatedUtc is { } created && created < WatchStart)
        {
            WatchComplete = true;
            return false;
        }

        if (!item.Deleted
            && item.CreatedUtc is not null
            && WatchedTypes.Contains(item.Type ?? string.Empty)
            && string.Equals(item.By, _ownUserName, StringComparison.Ordinal))
        {
            _watched.Add(item);
        }

        return true;
    }

    internal IEnumerable<HackerNewsReplyCandidate> ReplyCandidates()
    {
        var candidates = _watched
            .SelectMany(parent => parent.Kids.Select(kid => new HackerNewsReplyCandidate(kid, parent)))
            .DistinctBy(candidate => candidate.Id, StringComparer.Ordinal);
        var ordered = IsFirstRead
            ? candidates.OrderByDescending(candidate => candidate.Id, IdOrder)
            : candidates.Where(candidate => IdOrder.Compare(candidate.Id, StoredId!) > 0).OrderBy(candidate => candidate.Id, IdOrder);
        foreach (var candidate in ordered.ToList())
        {
            yield return candidate;
        }

        _candidatesExhausted = true;
    }

    internal bool IsKnown(HackerNewsReplyCandidate candidate) =>
        _known.Contains(HackerNewsId.BuildExternalId(candidate.Id, candidate.Parent.Id));

    internal void MarkHandled(HackerNewsReplyCandidate candidate) => _handled.Add(candidate.Id);

    internal bool AcceptReply(HackerNewsReplyCandidate candidate, NetworkCallResult<HackerNewsItem> call)
    {
        _replyFetches++;
        if (call.Kind == NetworkCallKind.Gone)
        {
            MarkHandled(candidate);
            return true;
        }

        if (call.Kind != NetworkCallKind.Ok || call.Value is not { } item)
        {
            LastError = SourceAccountErrors.HackerNewsUnavailable;
            return false;
        }

        MarkHandled(candidate);
        if (IsFirstRead && item.CreatedUtc is { } created && created < WindowStart)
        {
            _walkEnded = true;
            return false;
        }

        if (HackerNewsItemMapper.ToReply(item, candidate.Parent, _ownUserName, NowUtc) is { } reply)
        {
            _fresh.Add((reply, candidate.Parent));
        }
        else if (item.By is null && !item.Deleted && !item.Dead)
        {
            NameDropped++;
        }

        return true;
    }

    internal void StopForTimeLimit() => LastError = SourceAccountErrors.HackerNewsTimeLimit;

    internal ChatFetchResult Unchanged(string? error) => new([], _cursors, error, false, 0);

    internal ChatFetchResult Result(Func<AddressedNotification, string, SourceMessage> toMessage)
    {
        if (!WatchComplete)
        {
            return Unchanged(LastError);
        }

        var oldestFirst = _fresh.OrderBy(entry => entry.Reply.Id, IdOrder).ToList();
        var subjects = oldestFirst.ToDictionary(entry => entry.Reply.Id, entry => SubjectOf(entry.Parent), StringComparer.Ordinal);
        if (!IsFirstRead)
        {
            var taken = oldestFirst.Take(HackerNewsDefaults.MaxNewMessagesPerPass).Select(entry => entry.Reply).ToList();
            return Build(taken, subjects, _handled.Count == 0 ? null : _handled[^1], 0, false, toMessage);
        }

        var (selected, skipped) = NotificationFirstReadRule.Select(
            oldestFirst.Select(entry => entry.Reply).ToList(), WindowStart, Boundary, BacklogBudget,
            HackerNewsDefaults.MaxNewMessagesPerPass, IdOrder);
        if (LastError is not null)
        {
            return Build(selected, subjects, null, skipped, false, toMessage);
        }

        var seen = _handled.Concat(_fetchedOwn).ToList();
        var watermark = seen.Count == 0 ? null : seen.Max(IdOrder);
        return Build(selected, subjects, watermark, skipped, _walkEnded || _candidatesExhausted, toMessage);
    }

    private static string SubjectOf(HackerNewsItem parent) =>
        TitledTypes.Contains(parent.Type ?? string.Empty) && !string.IsNullOrEmpty(parent.Title)
            ? parent.Title
            : HackerNewsApiConstants.SiteLabel;

    private ChatFetchResult Build(
        IReadOnlyList<AddressedNotification> taken, IReadOnlyDictionary<string, string> subjects, string? watermark, int skipped,
        bool walked, Func<AddressedNotification, string, SourceMessage> toMessage)
    {
        var messages = taken.Select(reply => toMessage(reply, subjects[reply.Id])).ToList();
        if (watermark is null)
        {
            return new ChatFetchResult(messages, _cursors, LastError, false, skipped, walked);
        }

        var newestCreated = taken.Count == 0 ? Stored?.LastActivityUtc : taken.Max(reply => reply.CreatedUtc);
        var cursors = _cursors
            .Where(cursor => cursor.CursorKind != ChatCursorKind.NotificationList)
            .Append(NotificationCursorRule.Advance(Stored, Account.Id, watermark, newestCreated, NowUtc, HackerNewsId.IsItemId))
            .ToList();
        return new ChatFetchResult(messages, cursors, LastError, false, skipped, walked);
    }
}
