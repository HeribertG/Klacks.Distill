// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The selection of the first read of a notification-list source: of the fresh notifications in the window, the newest ones from the
/// boundary on (live) are kept up to the cap, then the newest ones before the boundary (backlog) up to the backlog budget and the cap
/// left; the result is ordered by the provider's id order, and every other notification in the window is counted as skipped.
/// Notifications before the window start are neither taken nor counted.
/// </summary>
internal static class NotificationFirstReadRule
{
    /// <param name="freshOldestFirst">The notifications not known yet, oldest first</param>
    /// <param name="windowStart">The earliest creation time the first read looks at</param>
    /// <param name="boundary">Where the backlog ends and live notifications begin</param>
    /// <param name="backlogBudget">How many backlog notifications may still be taken</param>
    /// <param name="cap">The most notifications one pass hands on</param>
    /// <param name="idOrder">The provider's id order</param>
    internal static (List<AddressedNotification> Taken, int Skipped) Select(
        IReadOnlyList<AddressedNotification> freshOldestFirst, DateTime windowStart, DateTime boundary, int backlogBudget, int cap,
        IComparer<string> idOrder)
    {
        var inWindow = freshOldestFirst.Where(item => item.CreatedUtc >= windowStart).ToList();
        var live = inWindow.Where(item => item.CreatedUtc >= boundary).TakeLast(cap).ToList();
        var backlog = inWindow
            .Where(item => item.CreatedUtc < boundary)
            .TakeLast(Math.Min(backlogBudget, cap - live.Count))
            .ToList();
        var taken = backlog.Concat(live).OrderBy(item => item.Id, idOrder).ToList();
        return (taken, inWindow.Count - taken.Count);
    }
}
