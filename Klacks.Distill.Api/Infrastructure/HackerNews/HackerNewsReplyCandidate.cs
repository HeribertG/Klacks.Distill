// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// One reply id to examine in a Hacker News pass, with the watched own item it hangs under. Its string form shows no id.
/// </summary>
/// <param name="Id">The id of the reply (a kid of the watched item)</param>
/// <param name="Parent">The watched own item</param>
internal sealed record HackerNewsReplyCandidate(string Id, HackerNewsItem Parent)
{
    private bool PrintMembers(System.Text.StringBuilder builder) => false;
}
