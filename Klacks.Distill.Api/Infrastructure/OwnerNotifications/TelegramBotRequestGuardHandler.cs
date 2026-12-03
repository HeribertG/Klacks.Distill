// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;
using Klacks.Distill.Api.Application.OwnerNotifications;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The second layer on the bot client, whoever built the request: the address must be absolute, HTTPS on the default port, on the
/// fixed host of <see cref="TelegramBotApiContract.BaseUri"/>, without user information or fragment, and the request must not set
/// its own <c>Host</c> header. The path must be the fixed base path, a token that passes <see cref="BotTokenRule"/>, and exactly one
/// of the three calls; each call has its one method, its body rule (the identity call and the updates call carry none, the send call
/// carries a JSON body) and its query keys (the updates call: the four of <see cref="TelegramBotApiContract.UpdatesQueryKeys"/>, each
/// at most once; the others none). Anything else throws <see cref="TelegramBotRequestRefusedException"/> before a connection is opened;
/// synchronous sending is refused the same way, because it would skip this check.
/// </summary>
public sealed class TelegramBotRequestGuardHandler : DelegatingHandler
{
    private const int PathPartCount = 2;
    private static readonly IReadOnlySet<string> NoQueryKeys = new HashSet<string>(StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, BotRoute> Routes = new Dictionary<string, BotRoute>(StringComparer.Ordinal)
    {
        [TelegramBotApiContract.GetMe] = new(HttpMethod.Get, HasBody: false, NoQueryKeys),
        [TelegramBotApiContract.GetUpdates] = new(HttpMethod.Get, HasBody: false, TelegramBotApiContract.UpdatesQueryKeys),
        [TelegramBotApiContract.SendMessage] = new(HttpMethod.Post, HasBody: true, NoQueryKeys),
    };

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new TelegramBotRequestRefusedException();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!IsAllowed(request))
        {
            throw new TelegramBotRequestRefusedException();
        }

        return base.SendAsync(request, cancellationToken);
    }

    private static bool IsAllowed(HttpRequestMessage request)
    {
        var fixedUri = TelegramBotApiContract.BaseUri;
        if (request.RequestUri is not { IsAbsoluteUri: true } uri
            || !string.Equals(uri.Scheme, fixedUri.Scheme, StringComparison.Ordinal)
            || !string.Equals(uri.IdnHost, fixedUri.IdnHost, StringComparison.OrdinalIgnoreCase)
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || uri.Fragment.Length > 0
            || request.Headers.Host is not null
            || !uri.AbsolutePath.StartsWith(fixedUri.AbsolutePath, StringComparison.Ordinal))
        {
            return false;
        }

        var parts = uri.AbsolutePath[fixedUri.AbsolutePath.Length..].Split(TelegramBotApiContract.PathSeparator);
        return parts.Length == PathPartCount
            && BotTokenRule.IsValid(parts[0])
            && Routes.TryGetValue(parts[1], out var route)
            && request.Method == route.Method
            && BodyIsAllowed(request.Content, route)
            && QueryIsAllowed(uri.Query, route.QueryKeys);
    }

    private static bool BodyIsAllowed(HttpContent? content, BotRoute route) =>
        route.HasBody
            ? content is not null && string.Equals(content.Headers.ContentType?.MediaType, MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase)
            : content is null;

    private static bool QueryIsAllowed(string query, IReadOnlySet<string> allowedKeys)
    {
        if (query.Length == 0)
        {
            return true;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in query.TrimStart(TelegramBotApiContract.QueryMark).Split(TelegramBotApiContract.QueryJoin))
        {
            var key = Uri.UnescapeDataString(part.Split(TelegramBotApiContract.QueryAssign)[0]);
            if (!allowedKeys.Contains(key) || !seen.Add(key))
            {
                return false;
            }
        }

        return true;
    }
}
