// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// One allowed request shape of a read-only client: the method, the path template and, optionally, the route's own query rule (GET) or
/// its mandatory body rule (POST).
/// </summary>
/// <param name="Method">The HTTP method; <see cref="ReadOnlyHttpAllowList"/> accepts GET, or POST with a body rule</param>
/// <param name="Template">The path template, such as <c>v0/item/{item}.json</c></param>
/// <param name="Query">The query rule of this route; null means the client-wide key list applies (Mastodon, Hacker News)</param>
/// <param name="Body">The body rule of a POST route (mandatory for POST, forbidden for GET)</param>
public sealed record AllowedRoute(HttpMethod Method, string Template, QueryRule? Query = null, RequestBodyRule? Body = null);
