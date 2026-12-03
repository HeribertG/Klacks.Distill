// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// The chat history after the trust boundary: the newest message of each 1:1 partner that came from someone else, in the order the
/// server sent them; the valid message ids of the whole answer in that order (own and room messages included, so the caller can move
/// its cursor past them); the number of messages dropped because an id, the time or the sender was malformed; and the number of
/// elements the answer held. The string form shows the counts only.
/// </summary>
/// <param name="Items">The direct messages from others</param>
/// <param name="SeenIds">The valid message ids of the answer, in the order the server sent them</param>
/// <param name="Dropped">Messages dropped for a malformed id, time or sender</param>
/// <param name="RawCount">Elements the answer held</param>
internal sealed record MisskeyChatPage(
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
