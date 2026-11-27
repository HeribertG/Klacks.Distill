// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// One match of <c>search.messages</c>. <see cref="Text"/> lives only in memory and is never logged; the string form leaves it out.
/// </summary>
public sealed record SlackSearchMatch(string ChannelId, string ChannelName, string Ts, string? UserId, string Text)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Ts)).Append(" = ").Append(Ts);
        return true;
    }
}
