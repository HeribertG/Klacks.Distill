// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// The only way Distill talks to Hacker News: two GET requests (<see cref="HackerNewsApiPaths.Templates"/>) on the one fixed host
/// <see cref="HackerNewsApiConstants.Host"/>, without any credential, cookie or query. Every request passes the allow-list
/// (<see cref="HackerNewsApiPaths.AllowList"/>) before anything is sent; a user name or an item id of the wrong shape is never sent and
/// ends as a failure. The request is sent and its answer bounded by <see cref="BoundedJsonResponse"/> with
/// <see cref="HackerNewsApiConstants.ClientOptions"/>: the answer must be JSON, at most <see cref="HackerNewsApiConstants.MaxResponseBytes"/>
/// bytes and <see cref="HackerNewsApiConstants.MaxJsonDepth"/> levels deep. Hacker News answers a JSON <c>null</c> with status 200 for
/// a user or an item it does not know, which is <see cref="NetworkCallKind.Gone"/>; a user record whose id differs from the asked name
/// is gone as well (user names are case-sensitive), an item whose id differs is a failure. Every other answer (any status other than
/// 200, a redirect, a non-JSON or unreadable answer, a network failure, a timeout, a refused private address) is a result, never an
/// exception; only a cancellation by the caller propagates. No URL from an answer is ever requested. Log lines carry the route label,
/// the account id, the kind and, for an exception, its type name only; never a user name, an id, a title or a text.
/// </summary>
/// <param name="httpClientFactory">Creates the named client without redirects, with a timeout and the private-address check</param>
/// <param name="options">The limits and headers of the Hacker News client, registered under its client name</param>
/// <param name="logger">Logs failures without content</param>
public sealed class HackerNewsApiClient(
    IHttpClientFactory httpClientFactory,
    [FromKeyedServices(HackerNewsApiConstants.HttpClientName)] NetworkClientOptions options,
    ILogger<HackerNewsApiClient> logger)
{
    private const char PathSeparator = '/';

    /// <summary>
    /// Reads the user record: Ok with the user, Gone for a JSON null or an id that differs from the asked name, Failed for a name of
    /// the wrong shape (nothing sent).
    /// </summary>
    /// <param name="accountId">The account the call is made for (log lines only)</param>
    /// <param name="userName">The case-sensitive Hacker News user name</param>
    /// <param name="cancellationToken">Cancels the call</param>
    public async Task<NetworkCallResult<HackerNewsUser>> GetUserAsync(Guid accountId, string userName, CancellationToken cancellationToken)
    {
        if (!HackerNewsUserName.IsUserName(userName))
        {
            return Refused<HackerNewsUser>(accountId, HackerNewsApiConstants.UserRoute, HackerNewsApiConstants.InvalidUserLabel);
        }

        using var reply = await GetAsync(accountId, HackerNewsApiConstants.UserRoute, HackerNewsApiPaths.UserPath(userName), cancellationToken);
        if (reply.Body is null)
        {
            return NetworkCallResult<HackerNewsUser>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var root = reply.Body.RootElement;
        if (root.ValueKind == JsonValueKind.Null)
        {
            return NetworkCallResult<HackerNewsUser>.Fail(NetworkCallKind.Gone);
        }

        if (HackerNewsItemMapper.MapUser(root) is not { } user)
        {
            return Unreadable<HackerNewsUser>(accountId, HackerNewsApiConstants.UserRoute);
        }

        return string.Equals(user.Id, userName, StringComparison.Ordinal)
            ? NetworkCallResult<HackerNewsUser>.Ok(user)
            : NetworkCallResult<HackerNewsUser>.Fail(NetworkCallKind.Gone);
    }

    /// <summary>
    /// Reads one item: Ok with the item, Gone for a JSON null, Failed for an id of the wrong shape (nothing sent) or an answer whose id
    /// differs.
    /// </summary>
    /// <param name="accountId">The account the call is made for (log lines only)</param>
    /// <param name="itemId">The item id</param>
    /// <param name="cancellationToken">Cancels the call</param>
    public async Task<NetworkCallResult<HackerNewsItem>> GetItemAsync(Guid accountId, string itemId, CancellationToken cancellationToken)
    {
        if (!HackerNewsId.IsItemId(itemId))
        {
            return Refused<HackerNewsItem>(accountId, HackerNewsApiConstants.ItemRoute, HackerNewsApiConstants.InvalidIdLabel);
        }

        using var reply = await GetAsync(accountId, HackerNewsApiConstants.ItemRoute, HackerNewsApiPaths.ItemPath(itemId), cancellationToken);
        if (reply.Body is null)
        {
            return NetworkCallResult<HackerNewsItem>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var root = reply.Body.RootElement;
        if (root.ValueKind == JsonValueKind.Null)
        {
            return NetworkCallResult<HackerNewsItem>.Fail(NetworkCallKind.Gone);
        }

        if (HackerNewsItemMapper.MapItem(root) is not { } item)
        {
            return Unreadable<HackerNewsItem>(accountId, HackerNewsApiConstants.ItemRoute);
        }

        return string.Equals(item.Id, itemId, StringComparison.Ordinal)
            ? NetworkCallResult<HackerNewsItem>.Ok(item)
            : Unreadable<HackerNewsItem>(accountId, HackerNewsApiConstants.ItemRoute);
    }

    private async Task<NetworkReply> GetAsync(Guid accountId, string route, string path, CancellationToken cancellationToken)
    {
        HackerNewsApiPaths.AllowList.EnsureAllowed(HttpMethod.Get, path);
        using var client = httpClientFactory.CreateClient(HackerNewsApiConstants.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUri(path));
        var reply = await BoundedJsonResponse.SendAsync(client, request, notFoundIsGone: false, options, cancellationToken);
        if (reply.Kind != NetworkCallKind.Ok)
        {
            if (reply.ExceptionType is { } exceptionType)
            {
                logger.LogWarning(
                    "Hacker News call {Route} for source account {AccountId} ended: {Kind} ({ExceptionType})",
                    route, accountId, reply.Kind, exceptionType);
            }
            else
            {
                logger.LogWarning("Hacker News call {Route} for source account {AccountId} ended: {Kind}", route, accountId, reply.Kind);
            }
        }

        return reply;
    }

    private static Uri BuildUri(string path) =>
        new UriBuilder(Uri.UriSchemeHttps, HackerNewsApiConstants.Host) { Path = PathSeparator + path }.Uri;

    private NetworkCallResult<T> Refused<T>(Guid accountId, string route, string label)
    {
        logger.LogWarning("Hacker News call {Route} for source account {AccountId} was not sent: {Result}", route, accountId, label);
        return NetworkCallResult<T>.Fail(NetworkCallKind.Failed);
    }

    private NetworkCallResult<T> Unreadable<T>(Guid accountId, string route)
    {
        logger.LogWarning(
            "Hacker News call {Route} for source account {AccountId} ended: {Kind}", route, accountId, NetworkCallKind.Failed);
        return NetworkCallResult<T>.Fail(NetworkCallKind.Failed);
    }
}
