// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The web link of a Hacker News reply: <c>https://news.ycombinator.com/item?id=&lt;reply id&gt;</c>. Built at read time only from the
/// reply id of the message's external id, validated again here (<see cref="HackerNewsId"/>, digits only), put into one fixed format,
/// so no input can add a path segment, a query parameter or a fragment; anything else gives null. Hacker News is never asked.
/// </summary>
public sealed class HackerNewsNoteLinkBuilder : INoteLinkBuilder
{
    private const string LinkFormat = "https://news.ycombinator.com/item?id={0}";

    public SourceKind Kind => SourceKind.HackerNews;

    public NoteOpenLink? Link(NoteLinkSource source) =>
        Build(source) is { } url ? NoteOpenLink.Direct(NoteOpenLinkKind.Exact, url) : null;

    public string? Build(NoteLinkSource source) =>
        HackerNewsId.TryParseExternalId(source.ExternalId, out var replyId, out _)
            ? string.Format(CultureInfo.InvariantCulture, LinkFormat, replyId)
            : null;
}
