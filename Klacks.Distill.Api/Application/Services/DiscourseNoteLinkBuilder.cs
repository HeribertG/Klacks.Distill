// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The web link of a Discourse post on the owner's own forum: <c>https://&lt;host&gt;/p/&lt;post id&gt;</c>. Built at read time only
/// from the account's stored host, validated again here (<see cref="NetworkHostRule"/>, so a tampered row gives no link), and the post
/// id of the message's external id (<see cref="DiscourseId"/>, digits only). Both parts are checked against their alphabet before
/// they are put into one fixed format, so no input can add a path segment, a query or a fragment; anything else gives null. The
/// forum is never asked; it redirects the short link to the post in its topic.
/// </summary>
public sealed class DiscourseNoteLinkBuilder : INoteLinkBuilder
{
    private const string LinkFormat = "https://{0}/p/{1}";

    public SourceKind Kind => SourceKind.Discourse;

    public NoteOpenLink? Link(NoteLinkSource source) =>
        Build(source) is { } url ? NoteOpenLink.Direct(NoteOpenLinkKind.Exact, url) : null;

    public string? Build(NoteLinkSource source)
    {
        var host = NetworkHostRule.Normalize(source.MailHost);
        if (host is null || !DiscourseId.IsId(source.ExternalId))
        {
            return null;
        }

        return string.Format(CultureInfo.InvariantCulture, LinkFormat, host, source.ExternalId);
    }
}
