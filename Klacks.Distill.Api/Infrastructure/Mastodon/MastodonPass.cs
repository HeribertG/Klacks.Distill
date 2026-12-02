// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// The state of one read of one Mastodon account: the notification-list cursor row it started from (its valid id, or none for a first
/// read), the mentions the pages gave (once per notification id), the newest valid id seen on any page (noise included), how many pages
/// were read, how many notifications were dropped as malformed, and how the pass ended. A pass is stopped early by a rate limit, a
/// page that reported no calls left, a failure, a page too large even for one notification, a refused token or the time limit; the 50-message cap is applied by
/// <see cref="Select"/>. <see cref="Select"/> decides what is handed on and where the cursor moves: after a pass that ended normally the
/// cursor moves to the newest valid id seen (noise needs no second look); after a pass that ended early, or that was cut by the
/// message cap, it moves only to the newest notification actually handled, so nothing unread is passed over. A notification the
/// instance dates after the time of the pass is taken with the time of the pass, so the retention rule can purge it. A first read keeps the
/// newest notifications of the account's window, at most the pass cap, of which at most the account's backlog budget are from before
/// its boundary; the rest is counted as skipped. The window starts at the boundary less the backlog days while backlog budget remains,
/// else at the boundary, and never before the retention floor.
/// </summary>
internal sealed class MastodonPass
{
    private static readonly Comparer<string> IdOrder = Comparer<string>.Create(NotificationCursorRule.CompareIds);

    private readonly List<AddressedNotification> _items = [];
    private readonly HashSet<string> _itemIds = new(StringComparer.Ordinal);
    private readonly IReadOnlyList<ChatCursor> _cursors;

    internal MastodonPass(
        SourceAccount account, string token, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, DateTime nowUtc)
    {
        Account = account;
        Token = token;
        Known = knownExternalIds;
        NowUtc = nowUtc;
        _cursors = cursors;
        Stored = cursors.FirstOrDefault(cursor => cursor.CursorKind == ChatCursorKind.NotificationList);
        StoredId = MastodonId.IsId(Stored?.LastTs) ? Stored!.LastTs : null;
        Boundary = ChatBacklog.BoundaryOf(account, nowUtc);
        BacklogBudget = ChatBacklog.Remaining(account, nowUtc);
        ReadMode = ReadModeOf(StricterMode(mode, account), account);
        var floorUtc = RetentionFloor.Of(nowUtc, PipelineDefaults.NoteRetentionDays);
        WindowStart = RetentionFloor.NoEarlierThan(BacklogBudget > 0 ? ChatBacklog.WindowStart(Boundary) : Boundary, floorUtc);
    }

    internal SourceAccount Account { get; }

    internal string Token { get; }

    internal IReadOnlySet<string> Known { get; }

    internal DateTime NowUtc { get; }

    internal ChatCursor? Stored { get; }

    internal string? StoredId { get; }

    internal bool IsFirstRead => StoredId is null;

    internal DateTime Boundary { get; }

    internal int BacklogBudget { get; }

    internal DateTime WindowStart { get; }

    internal NotificationReadMode ReadMode { get; }

    internal int PagesRead { get; private set; }

    internal int Dropped { get; private set; }

    internal string? NewestSeenId { get; private set; }

    internal bool Stopped { get; private set; }

    internal bool SignInRequired { get; private set; }

    internal string? LastError { get; private set; }

    internal bool WalkEnded { get; set; }

    internal bool BacklogWalked => IsFirstRead && WalkEnded;

    internal static SourceProcessingMode StricterMode(SourceProcessingMode mode, SourceAccount account) =>
        mode == SourceProcessingMode.Distill
        && SourceProcessingRules.EffectiveMode(account.Kind, account.ProcessingMode) == SourceProcessingMode.Distill
            ? SourceProcessingMode.Distill
            : SourceProcessingMode.NotifyOnly;

    internal static NotificationReadMode ReadModeOf(SourceProcessingMode mode, SourceAccount account) =>
        mode == SourceProcessingMode.Distill ? NotificationReadMode.Text
        : account.NotifyPreviewEnabled ? NotificationReadMode.Preview
        : NotificationReadMode.None;

    internal static string ExternalIdOf(AddressedNotification notification) =>
        MastodonId.BuildExternalId(notification.Id, notification.ItemId);

    internal bool Accept(NetworkCallResult<MastodonNotificationPage> result)
    {
        switch (result.Kind)
        {
            case NetworkCallKind.Ok when result.Value is { } page:
                Add(page);
                if (result.LimitReached)
                {
                    Stop(SourceAccountErrors.MastodonRateLimited);
                }

                return true;
            case NetworkCallKind.SignInRequired:
                SignInRequired = true;
                Stop(SourceAccountErrors.SignInRequired);
                return false;
            case NetworkCallKind.RateLimited:
                Stop(SourceAccountErrors.MastodonRateLimited);
                return false;
            case NetworkCallKind.TooLarge:
                Stop(SourceAccountErrors.MastodonItemTooLarge);
                return false;
            default:
                Stop(SourceAccountErrors.MastodonUnavailable);
                return false;
        }
    }

    internal void StopForTimeLimit() => Stop(SourceAccountErrors.MastodonTimeLimit);

    internal MastodonSelection Select()
    {
        var ordered = _items.OrderBy(item => item.Id, IdOrder).ToList();
        var fresh = ordered.Where(item => !Known.Contains(ExternalIdOf(item))).ToList();
        var skipped = 0;
        var capped = false;
        List<AddressedNotification> taken;
        if (IsFirstRead)
        {
            (taken, skipped) = FirstReadSelection(fresh);
        }
        else
        {
            capped = fresh.Count > MastodonDefaults.MaxNewMessagesPerPass;
            taken = fresh.Take(MastodonDefaults.MaxNewMessagesPerPass).ToList();
        }

        var cursorId = capped ? taken[^1].Id : Stopped ? ordered.LastOrDefault()?.Id : NewestSeenId ?? ordered.LastOrDefault()?.Id;
        var created = cursorId is null
            ? null
            : ordered.LastOrDefault(item => NotificationCursorRule.CompareIds(item.Id, cursorId) <= 0)?.CreatedUtc;
        return new MastodonSelection(taken, skipped, cursorId, created);
    }

    internal IReadOnlyList<ChatCursor> CursorSet(MastodonSelection selection) =>
        _cursors
            .Where(cursor => cursor.CursorKind != ChatCursorKind.NotificationList)
            .Append(NotificationCursorRule.Advance(
                Stored, Account.Id, selection.CursorId, selection.CursorCreatedUtc ?? Stored?.LastActivityUtc, NowUtc, MastodonId.IsId))
            .ToList();

    private (List<AddressedNotification> Taken, int Skipped) FirstReadSelection(List<AddressedNotification> fresh)
    {
        var inWindow = fresh.Where(item => item.CreatedUtc >= WindowStart).ToList();
        var live = inWindow.Where(item => item.CreatedUtc >= Boundary).TakeLast(MastodonDefaults.MaxNewMessagesPerPass).ToList();
        var backlog = inWindow
            .Where(item => item.CreatedUtc < Boundary)
            .TakeLast(Math.Min(BacklogBudget, MastodonDefaults.MaxNewMessagesPerPass - live.Count))
            .ToList();
        var taken = backlog.Concat(live).OrderBy(item => item.Id, IdOrder).ToList();
        return (taken, inWindow.Count - taken.Count);
    }

    private void Add(MastodonNotificationPage page)
    {
        PagesRead++;
        Dropped += page.Dropped;
        foreach (var item in page.Items.Where(item => _itemIds.Add(item.Id)))
        {
            _items.Add(item.CreatedUtc > NowUtc ? item with { CreatedUtc = NowUtc } : item);
        }

        if (page.NewestId is { } newest && (NewestSeenId is null || NotificationCursorRule.CompareIds(newest, NewestSeenId) > 0))
        {
            NewestSeenId = newest;
        }
    }

    private void Stop(string error)
    {
        Stopped = true;
        LastError = error;
    }
}
