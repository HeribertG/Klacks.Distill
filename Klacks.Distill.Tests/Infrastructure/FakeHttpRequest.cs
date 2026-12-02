// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// One request a fake HTTP server (Mastodon, Hacker News) saw: HTTP method, address, path without the leading slash, decoded query, raw body,
/// the authorization header and the names and values of all headers.
/// </summary>
internal sealed record FakeHttpRequest(
    HttpMethod HttpMethod, Uri Uri, string Path, IReadOnlyDictionary<string, string> Query, string Body,
    string? AuthorizationScheme, string? AuthorizationParameter, IReadOnlyDictionary<string, string> Headers);
