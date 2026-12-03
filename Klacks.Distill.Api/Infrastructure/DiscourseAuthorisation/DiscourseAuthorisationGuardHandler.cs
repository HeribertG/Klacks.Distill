// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// The guard on the Discourse authorisation client: every request that leaves through it is checked here, whoever built it. The
/// address must be absolute HTTPS on the default port, without user info, query or fragment, to a host in its normalised public form
/// (<see cref="NetworkHostRule"/>); the request must not set its own <c>Host</c> header and never carries a <c>User-Api-Key</c> or
/// <c>User-Api-Client-Id</c> header; the method and path must be one of the four <see cref="DiscourseAuthorisationRoutes.All"/>; a
/// POST must carry a JSON body of known length between 1 and <see cref="DiscourseAuthorisationConstants.MaxBodyBytes"/> bytes, and a
/// HEAD or GET no body at all. Anything else throws <see cref="ReadOnlyRequestRefusedException"/> before a connection is opened;
/// synchronous sending is refused the same way, because it would skip this check.
/// </summary>
public sealed class DiscourseAuthorisationGuardHandler : DelegatingHandler
{
    private const char PathSeparator = '/';
    private const string DoublePathSeparator = "//";

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new ReadOnlyRequestRefusedException();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is not { IsAbsoluteUri: true } uri
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0
            || request.Headers.Host is not null
            || request.Headers.Contains(DiscourseApiConstants.KeyHeader)
            || request.Headers.Contains(DiscourseAuthorisationConstants.ClientIdHeader)
            || !string.Equals(NetworkHostRule.Normalize(uri.IdnHost), uri.IdnHost, StringComparison.Ordinal)
            || !DiscourseAuthorisationRoutes.All.Contains((request.Method, uri.AbsolutePath.TrimStart(PathSeparator)))
            || uri.AbsolutePath.StartsWith(DoublePathSeparator, StringComparison.Ordinal)
            || !BodyIsAllowed(request))
        {
            throw new ReadOnlyRequestRefusedException();
        }

        return base.SendAsync(request, cancellationToken);
    }

    private static bool BodyIsAllowed(HttpRequestMessage request) =>
        request.Method == HttpMethod.Post
            ? request.Content is { } content
                && string.Equals(content.Headers.ContentType?.MediaType, MediaTypeNames.Application.Json, StringComparison.Ordinal)
                && content.Headers.ContentLength is > 0 and <= DiscourseAuthorisationConstants.MaxBodyBytes
            : request.Content is null;
}
