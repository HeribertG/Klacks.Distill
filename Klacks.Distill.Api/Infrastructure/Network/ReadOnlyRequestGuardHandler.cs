// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The second layer of the read-only rule, on the named HTTP client itself: every request that leaves through the client is checked
/// here, whoever built it. The address must be absolute and HTTPS on the default port, without user info, the request must not set its
/// own <c>Host</c> header, the address host must pass the allow-list's host predicate
/// (<see cref="ReadOnlyHttpAllowList.IsAllowedHost"/>), the method and the path of the request that is actually sent must pass the allow-list, the query may only
/// hold the allowed keys (each at most once), and a body is never sent; anything else throws
/// <see cref="ReadOnlyRequestRefusedException"/> before a connection is opened.
/// </summary>
/// <param name="allowList">The allowed method and paths</param>
/// <param name="allowedQueryKeys">The query keys a request may carry</param>
public sealed class ReadOnlyRequestGuardHandler(ReadOnlyHttpAllowList allowList, IReadOnlySet<string> allowedQueryKeys) : DelegatingHandler
{
    private const char QueryMark = '?';
    private const char QueryJoin = '&';
    private const char QueryAssign = '=';

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is not null
            || request.RequestUri is not { IsAbsoluteUri: true } uri
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || request.Headers.Host is not null
            || !allowList.IsAllowedHost(uri.IdnHost)
            || !allowList.IsAllowed(request.Method, uri.AbsolutePath)
            || !QueryIsAllowed(uri.Query))
        {
            throw new ReadOnlyRequestRefusedException();
        }

        return base.SendAsync(request, cancellationToken);
    }

    private bool QueryIsAllowed(string query)
    {
        if (query.Length == 0)
        {
            return true;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in query.TrimStart(QueryMark).Split(QueryJoin))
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
