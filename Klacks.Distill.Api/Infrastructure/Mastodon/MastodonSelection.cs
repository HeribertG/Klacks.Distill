// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// What one Mastodon pass hands on: the notifications to turn into messages (oldest id first), how many were left out on purpose in
/// a first read (beyond the budget), the notification id the cursor moves to (null when nothing moves it) and the creation time of the
/// newest addressed notification at or before that id (null when there is none).
/// </summary>
/// <param name="Taken">The notifications to hand on, oldest id first</param>
/// <param name="Skipped">Notifications of a first read dropped on purpose because of the per-pass and backlog budgets</param>
/// <param name="CursorId">The id the notification-list cursor moves to, or null</param>
/// <param name="CursorCreatedUtc">Creation time of the newest addressed notification at or before <paramref name="CursorId"/>, or null</param>
internal sealed record MastodonSelection(
    IReadOnlyList<AddressedNotification> Taken, int Skipped, string? CursorId, DateTime? CursorCreatedUtc);
