// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One Telegram chat as Distill addresses it within one pass: its kind, its id and the access hash Telegram gave in the same pass. The
/// access hash lives only in memory ("access hashes may not be reused across … login/auth sessions", core.telegram.org/api/peers) and
/// is never stored or printed; <see cref="Key"/> is the stored peer key (<see cref="TelegramMessageId.PeerKey"/>).
/// </summary>
public sealed record TelegramPeer(TelegramPeerKind Kind, long Id, long AccessHash)
{
    public string Key => TelegramMessageId.PeerKey(Kind, Id);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind).Append(", ").Append(nameof(Id)).Append(" = ").Append(Id);
        return true;
    }
}
