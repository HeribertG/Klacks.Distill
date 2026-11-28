// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The signed-in Telegram user: his id, first name (cleaned and capped) and the last two digits of his phone number (never the
/// number). The string form shows the user id only.
/// </summary>
public sealed record TelegramSelf(long UserId, string FirstName, string PhoneLastDigits)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(UserId)).Append(" = ").Append(UserId);
        return true;
    }
}
