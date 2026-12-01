// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The web link of a Mastodon status on the owner's own instance: <c>https://&lt;host&gt;/web/statuses/&lt;status id&gt;</c>. Built at read
/// time only from the account's stored host, validated again here (<see cref="NetworkHostRule"/>, so a tampered row gives no link), and
/// the status id of the message's external id (<see cref="MastodonId"/>, digits only). Both parts are checked against their alphabet
/// before they are put into one fixed format, so no input can add a path segment, a query or a fragment; anything else gives null.
/// The instance is never asked. The route <c>/web/statuses/&lt;id&gt;</c> is not on the documentation pages read for the plan and is
/// checked in the supervised run.
/// </summary>
public sealed class MastodonNoteLinkBuilder : INoteLinkBuilder
{
    private const string LinkFormat = "https://{0}/web/statuses/{1}";

    public SourceKind Kind => SourceKind.Mastodon;

    public NoteOpenLink? Link(NoteLinkSource source) =>
        Build(source) is { } url ? NoteOpenLink.Direct(NoteOpenLinkKind.Exact, url) : null;

    public string? Build(NoteLinkSource source)
    {
        var host = NetworkHostRule.Normalize(source.MailHost);
        if (host is null || !MastodonId.TryParseExternalId(source.ExternalId, out _, out var statusId))
        {
            return null;
        }

        return string.Format(CultureInfo.InvariantCulture, LinkFormat, host, statusId);
    }
}
