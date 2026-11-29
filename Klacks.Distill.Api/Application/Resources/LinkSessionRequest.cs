// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the supervisor needs to start a linking helper on a fresh store: the account id (pre-generated for a new link, the existing
/// one for a re-link), the link id (the store folder), the network, the new store key, the method and the phone number. The string
/// form shows the ids and the network only.
/// </summary>
public sealed record LinkSessionRequest(
    Guid AccountId, Guid LinkId, HelperNetwork Network, byte[] StoreKey, LinkMethod Method, string? Phone)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AccountId)).Append(" = ").Append(AccountId).Append(", ").Append(nameof(LinkId)).Append(" = ").Append(LinkId)
            .Append(", ").Append(nameof(Network)).Append(" = ").Append(Network);
        return true;
    }
}
