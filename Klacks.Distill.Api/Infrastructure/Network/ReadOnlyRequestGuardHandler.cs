// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The second layer of the read-only rule, on the named HTTP client itself: every request that leaves through the client is checked
/// here, whoever built it. The address must be absolute and HTTPS on the default port, without user info, the request must not set its
/// own <c>Host</c> header, the address host must pass the allow-list's host predicate
/// (<see cref="ReadOnlyHttpAllowList.IsAllowedHost"/>), the method and the path of the request that is actually sent must pass the
/// allow-list, and the query and the body must pass the matched route; anything else throws <see cref="ReadOnlyRequestRefusedException"/>
/// before a connection is opened. A GET route never takes a body; when it carries its own <see cref="QueryRule"/>, that rule replaces
/// the client-wide key list: every key needs a value that passes the key's predicate after unescaping, no key may repeat, and every
/// required key must be present. A POST route never takes a query; with <see cref="RequestBodyRule.Empty"/> it takes no content at all,
/// otherwise the content must be a <see cref="ByteArrayContent"/> of type <c>application/json</c> (charset absent or UTF-8, no other
/// parameter), without content encoding or chunked transfer, with a declared length from 2 bytes to the list's
/// <see cref="ReadOnlyHttpAllowList.MaxBodyBytes"/> that equals the bytes, and the bytes must pass <see cref="RequestBodyCheck"/>. The
/// checked bytes are what is sent: the content is replaced by a new one holding exactly those bytes. Synchronous sending is refused
/// (it would skip this check). Nothing here logs; a refusal names neither the path nor the body.
/// </summary>
/// <param name="allowList">The allowed method and paths</param>
/// <param name="allowedQueryKeys">The query keys a request may carry on a GET route without its own query rule</param>
public sealed class ReadOnlyRequestGuardHandler(ReadOnlyHttpAllowList allowList, IReadOnlySet<string> allowedQueryKeys) : DelegatingHandler
{
    private const int QueryMarkLength = 1;
    private const char QueryJoin = '&';
    private const char QueryAssign = '=';
    private const int KeyAndValue = 2;
    private const int MinBodyBytes = 2;
    private const string CharSetParameter = "charset";

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new ReadOnlyRequestRefusedException();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is not { IsAbsoluteUri: true } uri
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || request.Headers.Host is not null
            || !allowList.IsAllowedHost(uri.IdnHost)
            || allowList.RouteOf(request.Method, uri.AbsolutePath) is not { } route
            || !QueryPasses(uri.Query, route)
            || !await BodyPassesAsync(request, route, cancellationToken))
        {
            throw new ReadOnlyRequestRefusedException();
        }

        return await base.SendAsync(request, cancellationToken);
    }

    private static bool IsJsonUtf8(MediaTypeHeaderValue? contentType) =>
        contentType is not null
        && string.Equals(contentType.MediaType, MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase)
        && contentType.Parameters.All(parameter => string.Equals(parameter.Name, CharSetParameter, StringComparison.OrdinalIgnoreCase))
        && contentType.Parameters.Count <= 1
        && (contentType.CharSet is null
            || string.Equals(contentType.CharSet, Encoding.UTF8.WebName, StringComparison.OrdinalIgnoreCase));

    private static bool QueryMatches(string query, QueryRule rule)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (query.Length > 0)
        {
            foreach (var part in PartsOf(query))
            {
                var pair = part.Split(QueryAssign, KeyAndValue);
                if (pair.Length != KeyAndValue)
                {
                    return false;
                }

                var key = Uri.UnescapeDataString(pair[0]);
                if (!rule.Values.TryGetValue(key, out var isValue)
                    || !seen.Add(key)
                    || !isValue(Uri.UnescapeDataString(pair[1])))
                {
                    return false;
                }
            }
        }

        return rule.Required.IsSubsetOf(seen);
    }

    private static string[] PartsOf(string query) => query[QueryMarkLength..].Split(QueryJoin);

    private bool QueryPasses(string query, AllowedRoute route)
    {
        if (route.Method == HttpMethod.Post)
        {
            return query.Length == 0;
        }

        return route.Query is { } rule ? QueryMatches(query, rule) : QueryIsAllowed(query);
    }

    private async Task<bool> BodyPassesAsync(HttpRequestMessage request, AllowedRoute route, CancellationToken cancellationToken)
    {
        if (route.Body is not { } rule || rule.IsEmpty)
        {
            return request.Content is null;
        }

        if (request.Content is not ByteArrayContent content
            || request.Headers.TransferEncodingChunked == true
            || request.Headers.TransferEncoding.Count > 0
            || !IsJsonUtf8(content.Headers.ContentType)
            || content.Headers.ContentEncoding.Count > 0
            || content.Headers.ContentLength is not { } length || length < MinBodyBytes || length > allowList.MaxBodyBytes)
        {
            return false;
        }

        var bytes = await content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length != length || !RequestBodyCheck.Passes(bytes, rule))
        {
            return false;
        }

        var checkedContent = new ByteArrayContent(bytes);
        checkedContent.Headers.ContentType = content.Headers.ContentType;
        request.Content = checkedContent;
        content.Dispose();
        return true;
    }

    private bool QueryIsAllowed(string query)
    {
        if (query.Length == 0)
        {
            return true;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in PartsOf(query))
        {
            var key = Uri.UnescapeDataString(part.Split(QueryAssign)[0]);
            if (!allowedQueryKeys.Contains(key) || !seen.Add(key))
            {
                return false;
            }
        }

        return true;
    }
}
