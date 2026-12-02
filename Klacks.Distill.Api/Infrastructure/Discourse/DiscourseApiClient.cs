// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// The only way Distill reads a Discourse forum: three GET requests (<see cref="DiscourseApiPaths.Templates"/>) on the owner's own
/// forum host, each with the user API key in the <c>User-Api-Key</c> header only, never in the address, and never with a client id
/// header (Discourse would move the key to a new client). Every request passes the allow-list (<see cref="DiscourseApiPaths.AllowList"/>)
/// before anything is sent, and the named client's guard checks it again with the list's query rule (<c>silent=true</c> required,
/// <c>recent</c> never). The host is validated again on every call (<see cref="NetworkHostRule"/>, exactly the normalised form); a key
/// that is not well-formed (<see cref="DiscourseUserApiKeyRules.IsKey"/>) is never sent and ends as sign-in required; a page outside
/// the first <see cref="DiscourseDefaults.MaxListPages"/> or a post id that is not a <see cref="DiscourseId"/> is never sent and ends as
/// a failure. No URL from an answer is ever requested (<c>load_more_notifications</c> is not read). The answer is bounded by
/// <see cref="BoundedJsonResponse"/> with <see cref="DiscourseApiConstants.ClientOptions"/>; a 403 whose body names the error type
/// <c>invalid_access</c> (a revoked, expired or unknown key) is sign-in required, any other 403 stays forbidden; a 404 is gone for a
/// post only. A failure is a result, never an exception; only a cancellation by the caller propagates. Log lines carry the route
/// label, the account id, the kind and, for an exception, its type name only; never the key, the host, an id, a name or a text.
/// </summary>
/// <param name="httpClientFactory">Creates the named client without redirects, with a timeout, the guard and the private-address check</param>
/// <param name="options">The limits and headers of the Discourse read client, registered under its client name</param>
/// <param name="logger">Logs failures without content</param>
public sealed class DiscourseApiClient(
    IHttpClientFactory httpClientFactory,
    [FromKeyedServices(DiscourseApiConstants.HttpClientName)] NetworkClientOptions options,
    ILogger<DiscourseApiClient> logger)
{
    private const char PathSeparator = '/';
    private const char QueryJoin = '&';
    private const char QueryAssign = '=';

    /// <summary>
    /// Reads who the key belongs to.
    /// </summary>
    /// <param name="accountId">The account the call is made for (log lines only); <see cref="Guid.Empty"/> before it exists</param>
    /// <param name="host">The normalised forum host</param>
    /// <param name="key">The plain user API key</param>
    /// <param name="cancellationToken">Cancels the call</param>
    public async Task<NetworkCallResult<DiscourseIdentity>> MeAsync(Guid accountId, string host, string key, CancellationToken cancellationToken)
    {
        using var reply = await GetAsync(accountId, DiscourseApiConstants.MeRoute, host, key, DiscourseApiPaths.Me, [], false, cancellationToken);
        if (reply.Body is null)
        {
            return Failed<DiscourseIdentity>(reply);
        }

        return DiscourseNotificationMapper.MapIdentity(reply.Body.RootElement) is { } identity
            ? NetworkCallResult<DiscourseIdentity>.Ok(identity)
            : Unreadable<DiscourseIdentity>(accountId, DiscourseApiConstants.MeRoute);
    }

    /// <summary>
    /// Reads one page of the addressed notifications, newest first.
    /// </summary>
    /// <param name="accountId">The account the call is made for (log lines only)</param>
    /// <param name="host">The normalised forum host</param>
    /// <param name="key">The plain user API key</param>
    /// <param name="page">The page, 0 for the newest</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<NetworkCallResult<DiscourseNotificationPage>> ListAsync(
        Guid accountId, string host, string key, int page, CancellationToken cancellationToken)
    {
        if (page < 0 || page >= DiscourseDefaults.MaxListPages)
        {
            return Refused<DiscourseNotificationPage>(accountId, DiscourseApiConstants.ListRoute, DiscourseApiConstants.InvalidPageLabel);
        }

        List<KeyValuePair<string, string>> query =
        [
            new(DiscourseApiConstants.FilterByTypesField, DiscourseNotificationTypes.FilterValue),
            new(DiscourseApiConstants.LimitField, DiscourseApiPaths.PageSizeText),
            new(DiscourseApiConstants.OffsetField, DiscourseApiPaths.OffsetOf(page)),
            new(DiscourseApiConstants.SilentField, DiscourseApiConstants.SilentValue),
        ];
        using var reply = await GetAsync(
            accountId, DiscourseApiConstants.ListRoute, host, key, DiscourseApiPaths.Notifications, query, false, cancellationToken);
        if (reply.Body is null)
        {
            return Failed<DiscourseNotificationPage>(reply);
        }

        return DiscourseNotificationMapper.MapPage(reply.Body.RootElement) is { } mapped
            ? NetworkCallResult<DiscourseNotificationPage>.Ok(mapped)
            : Unreadable<DiscourseNotificationPage>(accountId, DiscourseApiConstants.ListRoute);
    }

    /// <summary>
    /// Reads one post: Ok with the post, Gone for a 404 or a deleted post, Failed for an answer about another post.
    /// </summary>
    /// <param name="accountId">The account the call is made for (log lines only)</param>
    /// <param name="host">The normalised forum host</param>
    /// <param name="key">The plain user API key</param>
    /// <param name="postId">The post id</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<NetworkCallResult<DiscoursePost>> GetPostAsync(
        Guid accountId, string host, string key, string postId, CancellationToken cancellationToken)
    {
        if (!DiscourseId.IsId(postId))
        {
            return Refused<DiscoursePost>(accountId, DiscourseApiConstants.PostRoute, DiscourseApiConstants.InvalidIdLabel);
        }

        using var reply = await GetAsync(
            accountId, DiscourseApiConstants.PostRoute, host, key, DiscourseApiPaths.PostPath(postId), [], true, cancellationToken);
        if (reply.Body is null)
        {
            return Failed<DiscoursePost>(reply);
        }

        var post = DiscourseNotificationMapper.MapPost(reply.Body.RootElement, out var gone);
        if (gone)
        {
            return NetworkCallResult<DiscoursePost>.Fail(NetworkCallKind.Gone);
        }

        return post is not null && string.Equals(post.Id, postId, StringComparison.Ordinal)
            ? NetworkCallResult<DiscoursePost>.Ok(post)
            : Unreadable<DiscoursePost>(accountId, DiscourseApiConstants.PostRoute);
    }

    private static NetworkCallResult<T> Failed<T>(NetworkReply reply) =>
        reply.Kind == NetworkCallKind.Forbidden && string.Equals(reply.ErrorType, DiscourseApiConstants.InvalidAccess, StringComparison.Ordinal)
            ? NetworkCallResult<T>.Fail(NetworkCallKind.SignInRequired, errorType: reply.ErrorType)
            : NetworkCallResult<T>.Fail(reply.Kind, reply.RetryAfterSeconds, reply.ErrorType);

    private async Task<NetworkReply> GetAsync(
        Guid accountId, string route, string host, string key, string path, IReadOnlyList<KeyValuePair<string, string>> query,
        bool notFoundIsGone, CancellationToken cancellationToken)
    {
        if (NetworkHostRule.Normalize(host) is not { } normalised || !string.Equals(normalised, host, StringComparison.Ordinal))
        {
            return NotSent(accountId, route, DiscourseApiConstants.InvalidHostLabel, NetworkCallKind.Failed);
        }

        if (!DiscourseUserApiKeyRules.IsKey(key))
        {
            return NotSent(accountId, route, DiscourseApiConstants.InvalidKeyLabel, NetworkCallKind.SignInRequired);
        }

        DiscourseApiPaths.AllowList.EnsureAllowed(HttpMethod.Get, path);
        using var client = httpClientFactory.CreateClient(DiscourseApiConstants.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUri(host, path, query));
        request.Headers.Add(DiscourseApiConstants.KeyHeader, key);
        var reply = await BoundedJsonResponse.SendAsync(client, request, notFoundIsGone, options, cancellationToken);
        NetworkCallLog.EndedIfFailed(logger, route, accountId, reply);
        return reply;
    }

    private static Uri BuildUri(string host, string path, IReadOnlyList<KeyValuePair<string, string>> query) =>
        new UriBuilder(Uri.UriSchemeHttps, host)
        {
            Path = PathSeparator + path,
            Query = string.Join(
                QueryJoin, query.Select(pair => Uri.EscapeDataString(pair.Key) + QueryAssign + Uri.EscapeDataString(pair.Value))),
        }.Uri;

    private NetworkReply NotSent(Guid accountId, string route, string label, NetworkCallKind kind)
    {
        logger.LogWarning("Discourse call {Route} for source account {AccountId} was not sent: {Result}", route, accountId, label);
        return NetworkReply.Failure(kind);
    }

    private NetworkCallResult<T> Refused<T>(Guid accountId, string route, string label)
    {
        logger.LogWarning("Discourse call {Route} for source account {AccountId} was not sent: {Result}", route, accountId, label);
        return NetworkCallResult<T>.Fail(NetworkCallKind.Failed);
    }

    private NetworkCallResult<T> Unreadable<T>(Guid accountId, string route)
    {
        logger.LogWarning(
            "Discourse call {Route} for source account {AccountId} ended: {Kind}", route, accountId, NetworkCallKind.Failed);
        return NetworkCallResult<T>.Fail(NetworkCallKind.Failed);
    }
}
