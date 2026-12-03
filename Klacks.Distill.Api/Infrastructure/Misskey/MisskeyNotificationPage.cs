// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// One page of the notification list after the trust boundary: the addressed notifications in the order the server sent them, the
/// valid notification ids of the whole page in that order (noise included, so the caller can tell an ascending answer from a
/// descending one and keep paging over a page of noise), the number of notifications dropped because an id, the time or the sender
/// was malformed, and the number of elements the answer held (an empty answer is the end of the list; a short one is not). The string
/// form shows the counts only.
/// </summary>
/// <param name="Items">The mentions, replies, quotes and direct notes of the page</param>
/// <param name="SeenIds">The valid notification ids of the page, in the order the server sent them</param>
/// <param name="Dropped">Notifications dropped for a malformed id, time or sender</param>
/// <param name="RawCount">Elements the answer held</param>
internal sealed record MisskeyNotificationPage(
    IReadOnlyList<AddressedNotification> Items, IReadOnlyList<string> SeenIds, int Dropped, int RawCount)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Items)).Append(" = ").Append(Items.Count)
            .Append(", ").Append(nameof(Dropped)).Append(" = ").Append(Dropped)
            .Append(", ").Append(nameof(RawCount)).Append(" = ").Append(RawCount);
        return true;
    }
}
