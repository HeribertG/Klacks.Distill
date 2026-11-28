// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A Telegram user as a response named him: id, display name (first and last name, else <c>@username</c>, else empty; cleaned and
/// capped), whether he is a bot and whether he is the account's own user. The string form shows the id only.
/// </summary>
public sealed record TelegramUserInfo(long Id, string Name, bool IsBot, bool IsSelf)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id);
        return true;
    }
}
