// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The Slack permalink of a message: <c>&lt;workspace&gt;archives/&lt;channel&gt;/p&lt;ts without the point&gt;</c>, for a thread reply with
/// <c>?thread_ts=&lt;parent&gt;&amp;cid=&lt;channel&gt;</c> (both forms as in Slack's <c>chat.getPermalink</c> reference, read 2026-11-27;
/// the Enterprise Grid host is an assumption checked in T10 of the supervised run). Built at read time only from the stored workspace
/// URL, validated again here (<see cref="SlackWorkspaceUrlRule"/>, so a tampered row gives no link), an upper-case Slack channel id and
/// timestamps of digits and one point. Every part is checked against that alphabet before it is put into a fixed format, so no input
/// can add a path segment, a query or a fragment; anything else gives null. Slack is never asked.
/// </summary>
public sealed class SlackNoteLinkBuilder : INoteLinkBuilder
{
    private const string LinkFormat = "{0}archives/{1}/p{2}";
    private const string ThreadQueryFormat = "?thread_ts={0}&cid={1}";
    private const string TimestampPoint = ".";

    public SourceKind Kind => SourceKind.Slack;

    public NoteOpenLink? Link(NoteLinkSource source) =>
        Build(source) is { } url ? NoteOpenLink.Direct(NoteOpenLinkKind.Exact, url) : null;

    public string? Build(NoteLinkSource source)
    {
        var workspace = SlackWorkspaceUrlRule.Normalize(source.WorkspaceUrl);
        if (workspace is null
            || !ChatMessageId.TryParse(source.ExternalId, out var channel, out var ts)
            || !channel.All(character => char.IsAsciiLetterUpper(character) || char.IsAsciiDigit(character)))
        {
            return null;
        }

        var link = string.Format(
            CultureInfo.InvariantCulture, LinkFormat, workspace, channel, ts.Replace(TimestampPoint, string.Empty, StringComparison.Ordinal));
        if (source.ThreadTs is null || source.ThreadTs == ts)
        {
            return link;
        }

        return ChatMessageId.IsTimestamp(source.ThreadTs)
            ? link + string.Format(CultureInfo.InvariantCulture, ThreadQueryFormat, source.ThreadTs, channel)
            : null;
    }
}
