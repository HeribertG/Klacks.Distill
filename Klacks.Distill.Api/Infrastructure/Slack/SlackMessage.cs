// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// One message of a history or replies answer. <see cref="Text"/> lives only in memory and is never logged; the string form leaves it
/// out. <see cref="FirstFileMimeType"/> is the MIME type of the first attached file (never downloaded), used only to label a message
/// without text (design Amendment A). <see cref="BotName"/> is the name a bot or app message carries itself (<c>bot_profile.name</c>,
/// else <c>username</c>), already cleaned and capped; empty when it carries none.
/// </summary>
public sealed record SlackMessage(
    string Ts, string? UserId, string Text, string? Subtype, string? BotId, string? ThreadTs, int ReplyCount, string? FirstFileMimeType = null,
    string BotName = "")
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Ts)).Append(" = ").Append(Ts).Append(", ").Append(nameof(ReplyCount)).Append(" = ").Append(ReplyCount);
        return true;
    }
}
