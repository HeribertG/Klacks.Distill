// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// One page of the notification list after the trust boundary: the addressed notifications in the order the instance sent them,
/// the number of notifications that were dropped because an id or the time was malformed, the number of notifications the page held,
/// and the oldest and newest valid notification id of the whole page (noise included), so that paging goes on when a page held only
/// noise. The counters are never logged with content.
/// </summary>
/// <param name="Items">The mentions, replies and direct messages of the page</param>
/// <param name="Dropped">Notifications dropped for a malformed id, time or sender</param>
/// <param name="RawCount">Notifications the answer held</param>
/// <param name="OldestId">The smallest valid notification id of the page, or null</param>
/// <param name="NewestId">The largest valid notification id of the page, or null</param>
public sealed record MastodonNotificationPage(
    IReadOnlyList<AddressedNotification> Items, int Dropped, int RawCount, string? OldestId, string? NewestId);
