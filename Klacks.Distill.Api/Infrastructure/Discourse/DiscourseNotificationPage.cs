// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// One page of the notification list after the trust boundary: the addressed notifications in the order the forum sent them, the ids
/// of every notification of the page with a valid id (noise and dropped items included, so the pass can tell where its stored cursor
/// lies), how many were dropped as malformed, and whether the page was full (as many notifications as one page holds, before any
/// filtering). Its string form shows the counts only.
/// </summary>
/// <param name="Items">The mentions, quotes, replies and private messages of the page</param>
/// <param name="SeenIds">Every valid notification id of the page</param>
/// <param name="Dropped">Notifications dropped for a malformed id, type, time, post id or author</param>
/// <param name="Full">True when the forum sent a whole page</param>
internal sealed record DiscourseNotificationPage(
    IReadOnlyList<DiscourseNotification> Items, IReadOnlyList<string> SeenIds, int Dropped, bool Full)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Items)).Append(" = ").Append(Items.Count)
            .Append(", ").Append(nameof(Dropped)).Append(" = ").Append(Dropped)
            .Append(", ").Append(nameof(Full)).Append(" = ").Append(Full);
        return true;
    }
}
