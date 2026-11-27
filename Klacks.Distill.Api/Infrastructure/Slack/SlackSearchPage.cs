// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <param name="Matches">Matches of this page, newest first</param>
/// <param name="Page">Number of this page, from 1</param>
/// <param name="Pages">Number of pages Slack has for the query</param>
/// <param name="Malformed">Matches the client dropped or neutralised because an id or timestamp was outside Slack's alphabet</param>
public sealed record SlackSearchPage(IReadOnlyList<SlackSearchMatch> Matches, int Page, int Pages, int Malformed = 0);
