// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <param name="Items">The items of this page, in Slack's order</param>
/// <param name="NextCursor">Cursor of the next page; null when there is none</param>
/// <param name="Malformed">Items the client dropped or neutralised because an id or timestamp was outside Slack's alphabet</param>
public sealed record SlackPage<T>(IReadOnlyList<T> Items, string? NextCursor, int Malformed = 0);
