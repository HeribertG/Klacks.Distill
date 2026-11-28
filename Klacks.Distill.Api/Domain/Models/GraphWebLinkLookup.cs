// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One Graph lookup: the kind, the unchecked <c>webLink</c> when exactly one mail was found, and the wait Graph asked for when it
/// throttled. A class, not a record, so that its text form never shows the link (it carries the mail's item id).
/// </summary>
public sealed class GraphWebLinkLookup
{
    private GraphWebLinkLookup(GraphWebLinkLookupKind kind, string? webLink, int? retryAfterSeconds)
    {
        Kind = kind;
        WebLink = webLink;
        RetryAfterSeconds = retryAfterSeconds;
    }

    public GraphWebLinkLookupKind Kind { get; }

    public string? WebLink { get; }

    public int? RetryAfterSeconds { get; }

    public static GraphWebLinkLookup Found(string webLink) => new(GraphWebLinkLookupKind.Found, webLink, null);

    public static GraphWebLinkLookup Of(GraphWebLinkLookupKind kind) => new(kind, null, null);

    public static GraphWebLinkLookup Limited(int? retryAfterSeconds) => new(GraphWebLinkLookupKind.RateLimited, null, retryAfterSeconds);
}
