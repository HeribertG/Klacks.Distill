// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A group, supergroup or channel as a response named it: its peer key (null for a channel, which has none), its title (cleaned and
/// capped) and whether it is a broadcast channel. The string form shows the peer key only.
/// </summary>
public sealed record TelegramChatInfo(string? PeerKey, string Title, bool IsBroadcast)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(PeerKey)).Append(" = ").Append(PeerKey);
        return true;
    }
}
