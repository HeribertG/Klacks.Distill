// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// What the fake Mastodon instance answers to one request: status, body, media type and extra headers.
/// </summary>
internal sealed record FakeMastodonAnswer(
    HttpStatusCode Status, string Body, string MediaType = MediaTypeNames.Application.Json, IReadOnlyDictionary<string, string>? Headers = null)
{
    internal static FakeMastodonAnswer Json(string body, IReadOnlyDictionary<string, string>? headers = null) =>
        new(HttpStatusCode.OK, body, Headers: headers);

    internal static FakeMastodonAnswer WithStatus(HttpStatusCode status, IReadOnlyDictionary<string, string>? headers = null) =>
        new(status, "{}", Headers: headers);
}
