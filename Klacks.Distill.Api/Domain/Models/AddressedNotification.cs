// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One notification of a network source that is addressed to the owner (a mention, a reply or a direct message), already reduced by
/// the provider adapter to plain, cleaned and cut text. The string form shows <see cref="Kind"/> and <see cref="Id"/> only, never a
/// text, a name or an address.
/// </summary>
/// <param name="Id">The provider's notification id</param>
/// <param name="ItemId">The id of the item behind the notification (the status id)</param>
/// <param name="Kind">What the notification says about the owner</param>
/// <param name="SenderName">Cleaned display name of the sender</param>
/// <param name="SenderAddress">The sender's address on the provider</param>
/// <param name="Text">Plain, cleaned and cut text of the item; may be empty</param>
/// <param name="CreatedUtc">Creation time of the notification, Kind Utc</param>
/// <param name="IsFromBot">True when the sender's account is flagged as a bot</param>
/// <param name="ContentLabel">Label key for an item without text, or null</param>
public sealed record AddressedNotification(
    string Id,
    string ItemId,
    NetworkNotificationKind Kind,
    string SenderName,
    string SenderAddress,
    string Text,
    DateTime CreatedUtc,
    bool IsFromBot,
    string? ContentLabel)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind)
            .Append(", ").Append(nameof(Id)).Append(" = ").Append(Id);
        return true;
    }
}
