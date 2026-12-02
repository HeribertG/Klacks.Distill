// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// The only way Distill talks to a Mastodon instance: four GET requests (<see cref="MastodonApiPaths.Templates"/>) on the owner's own
/// instance host, each with the access token in the <c>Authorization</c> header, never in the address. Every request passes the
/// allow-list (<see cref="MastodonApiPaths.AllowList"/>) before anything is sent; the host is validated again on every call
/// (<see cref="NetworkHostRule"/>, it must be exactly the normalised form) and a token that is not well-formed
/// (<see cref="MastodonTokenRules.IsToken"/>) is never sent and ends like a refused token. No URL from an answer is ever requested:
/// the <c>Link</c> header is not read, a redirect is a failure, and ids of the next request are validated
/// (<see cref="MastodonId"/>) and built into the address from the stored host. The request is sent and its answer bounded by
/// <see cref="BoundedJsonResponse"/> with <see cref="MastodonApiConstants.ClientOptions"/>: the answer must be JSON, at most
/// <see cref="MastodonApiConstants.MaxResponseBytes"/> bytes and <see cref="MastodonDefaults.MaxJsonDepth"/> levels deep.
/// The answer becomes a <see cref="NetworkCallKind"/>: ok, rate limited (429, with the numeric <c>Retry-After</c>), sign-in required
/// (401), forbidden (403), gone (404 on one notification), too large (a JSON answer over the size cap or nested deeper than the limit;
/// the caller may ask for less), or failed (any other status, a redirect, a network failure, a timeout, a refused private address, a
/// non-JSON or unreadable answer). The timeout of the named client also bounds the reading of the body (the client's own timeout
/// stops at the headers), so a host that stalls in the middle of an answer ends as a failure. A failure is a result, never an exception; only a
/// cancellation by the caller propagates. A 200 whose <c>X-RateLimit-Remaining</c> is 0 is used and marked
/// <see cref="NetworkCallResult{T}.LimitReached"/>. Log lines carry the route label, the account id, the kind and, for an exception,
/// its type name only; never the token, a host, an address, an id, a text or an exception message.
/// The client is the trust boundary for the instance's data (<see cref="MastodonNotificationMapper"/> for the list).
/// </summary>
/// <param name="httpClientFactory">Creates the named client without redirects, with a timeout and the private-address check</param>
/// <param name="options">The limits and headers of the Mastodon client, registered under its client name</param>
/// <param name="logger">Logs failures without content</param>
public sealed class MastodonApiClient(
    IHttpClientFactory httpClientFactory,
    [FromKeyedServices(MastodonApiConstants.HttpClientName)] NetworkClientOptions options,
    ILogger<MastodonApiClient> logger)
{
    private const char PathSeparator = '/';
    private const char QueryJoin = '&';
    private const char QueryAssign = '=';

    public async Task<NetworkCallResult<MastodonAppScopes>> AppScopesAsync(
        Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        using var reply = await GetAsync(
            accountId, MastodonApiConstants.AppRoute, host, token, MastodonApiPaths.AppVerify, [], cancellationToken);
        if (reply.Body is null)
        {
            return NetworkCallResult<MastodonAppScopes>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var root = reply.Body.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Unreadable<MastodonAppScopes>(accountId, MastodonApiConstants.AppRoute);
        }

        return NetworkCallResult<MastodonAppScopes>.Ok(ScopesOf(root), reply.LimitReached);
    }

    public async Task<NetworkCallResult<MastodonIdentity>> VerifyAccountAsync(
        Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        using var reply = await GetAsync(
            accountId, MastodonApiConstants.MeRoute, host, token, MastodonApiPaths.AccountVerify, [], cancellationToken);
        if (reply.Body is null)
        {
            return NetworkCallResult<MastodonIdentity>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var root = reply.Body.RootElement;
        var id = MastodonJsonReader.ReadString(root, MastodonApiConstants.IdProperty);
        var acct = TextSanitizer.CleanName(MastodonJsonReader.ReadString(root, MastodonApiConstants.AcctProperty), FieldLimits.NameLength);
        if (!MastodonId.IsId(id) || acct.Length == 0)
        {
            return Unreadable<MastodonIdentity>(accountId, MastodonApiConstants.MeRoute);
        }

        var displayName = TextSanitizer.CleanName(
            MastodonJsonReader.ReadString(root, MastodonApiConstants.DisplayNameProperty), FieldLimits.NameLength);
        return NetworkCallResult<MastodonIdentity>.Ok(new MastodonIdentity(id, acct, displayName), reply.LimitReached);
    }

    public async Task<NetworkCallResult<MastodonNotificationPage>> ListMentionsAsync(
        Guid accountId, string host, string token, string? minId, string? maxId, string ownAccountId, int limit,
        CancellationToken cancellationToken)
    {
        if ((minId is not null && !MastodonId.IsId(minId)) || (maxId is not null && !MastodonId.IsId(maxId)))
        {
            return Refused<MastodonNotificationPage>(accountId, MastodonApiConstants.ListRoute, MastodonApiConstants.InvalidIdLabel);
        }

        var query = new List<KeyValuePair<string, string>>
        {
            new(MastodonApiConstants.TypesField, MastodonApiConstants.AddressedType),
            new(MastodonApiConstants.LimitField, limit.ToString(CultureInfo.InvariantCulture)),
        };
        if (minId is not null)
        {
            query.Add(new(MastodonApiConstants.MinIdField, minId));
        }

        if (maxId is not null)
        {
            query.Add(new(MastodonApiConstants.MaxIdField, maxId));
        }

        using var reply = await GetAsync(
            accountId, MastodonApiConstants.ListRoute, host, token, MastodonApiPaths.Notifications, query, cancellationToken);
        if (reply.Body is null)
        {
            return NetworkCallResult<MastodonNotificationPage>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var root = reply.Body.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
        {
            return Unreadable<MastodonNotificationPage>(accountId, MastodonApiConstants.ListRoute);
        }

        return NetworkCallResult<MastodonNotificationPage>.Ok(PageOf(root, ownAccountId, host), reply.LimitReached);
    }

    public async Task<NetworkCallResult<AddressedNotification>> GetNotificationAsync(
        Guid accountId, string host, string token, string notificationId, string ownAccountId, CancellationToken cancellationToken)
    {
        if (!MastodonId.IsId(notificationId))
        {
            return Refused<AddressedNotification>(accountId, MastodonApiConstants.OneRoute, MastodonApiConstants.InvalidIdLabel);
        }

        using var reply = await GetAsync(
            accountId, MastodonApiConstants.OneRoute, host, token, MastodonApiPaths.NotificationPath(notificationId), [], cancellationToken);
        if (reply.Body is null)
        {
            return NetworkCallResult<AddressedNotification>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var item = MastodonNotificationMapper.Map(reply.Body.RootElement, ownAccountId, host, out var dropped);
        if (item is not null)
        {
            return NetworkCallResult<AddressedNotification>.Ok(item, reply.LimitReached);
        }

        return dropped
            ? Unreadable<AddressedNotification>(accountId, MastodonApiConstants.OneRoute)
            : NetworkCallResult<AddressedNotification>.Fail(NetworkCallKind.Gone);
    }

    private static MastodonNotificationPage PageOf(JsonElement list, string ownAccountId, string host)
    {
        var items = new List<AddressedNotification>();
        var dropped = 0;
        var rawCount = 0;
        string? oldest = null;
        string? newest = null;
        foreach (var element in list.EnumerateArray())
        {
            rawCount++;
            var rawId = MastodonJsonReader.ReadString(element, MastodonApiConstants.IdProperty);
            if (MastodonId.IsId(rawId))
            {
                oldest = oldest is null || NotificationCursorRule.CompareIds(rawId, oldest) < 0 ? rawId : oldest;
                newest = newest is null || NotificationCursorRule.CompareIds(rawId, newest) > 0 ? rawId : newest;
            }

            var item = MastodonNotificationMapper.Map(element, ownAccountId, host, out var wasDropped);
            if (item is not null)
            {
                items.Add(item);
            }

            if (wasDropped)
            {
                dropped++;
            }
        }

        return new MastodonNotificationPage(items, dropped, rawCount, oldest, newest);
    }

    private static MastodonAppScopes ScopesOf(JsonElement root)
    {
        var scopes = MastodonJsonReader.Child(root, MastodonApiConstants.ScopesProperty);
        return scopes.ValueKind switch
        {
            JsonValueKind.Array => new MastodonAppScopes(
                scopes.EnumerateArray()
                    .Where(scope => scope.ValueKind == JsonValueKind.String)
                    .Select(scope => scope.GetString()!)
                    .Distinct(StringComparer.Ordinal)
                    .ToList(),
                scopes.EnumerateArray().All(scope => scope.ValueKind == JsonValueKind.String)),
            JsonValueKind.String => new MastodonAppScopes(MastodonScopeRule.Split(scopes.GetString()), true),
            _ => new MastodonAppScopes([], false),
        };
    }

    private async Task<NetworkReply> GetAsync(
        Guid accountId, string route, string host, string token, string path, IReadOnlyList<KeyValuePair<string, string>> query,
        CancellationToken cancellationToken)
    {
        if (NetworkHostRule.Normalize(host) is not { } normalised || !string.Equals(normalised, host, StringComparison.Ordinal))
        {
            return NotSent(accountId, route, MastodonApiConstants.InvalidHostLabel, NetworkCallKind.Failed);
        }

        if (!MastodonTokenRules.IsToken(token))
        {
            return NotSent(accountId, route, MastodonApiConstants.InvalidTokenLabel, NetworkCallKind.SignInRequired);
        }

        var reply = await SendAsync(route, host, MastodonTokenRules.Normalize(token), path, query, cancellationToken);
        if (reply.Kind != NetworkCallKind.Ok)
        {
            if (reply.ExceptionType is { } exceptionType)
            {
                logger.LogWarning(
                    "Mastodon call {Route} for source account {AccountId} ended: {Kind} ({ExceptionType})",
                    route, accountId, reply.Kind, exceptionType);
            }
            else
            {
                logger.LogWarning("Mastodon call {Route} for source account {AccountId} ended: {Kind}", route, accountId, reply.Kind);
            }
        }

        return reply;
    }

    private async Task<NetworkReply> SendAsync(
        string route, string host, string token, string path, IReadOnlyList<KeyValuePair<string, string>> query,
        CancellationToken cancellationToken)
    {
        MastodonApiPaths.AllowList.EnsureAllowed(HttpMethod.Get, path);
        using var client = httpClientFactory.CreateClient(MastodonApiConstants.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUri(host, path, query));
        request.Headers.Authorization = new AuthenticationHeaderValue(MastodonApiConstants.BearerScheme, token);
        return await BoundedJsonResponse.SendAsync(
            client, request, route == MastodonApiConstants.OneRoute, options, cancellationToken);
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
        logger.LogWarning("Mastodon call {Route} for source account {AccountId} was not sent: {Result}", route, accountId, label);
        return NetworkReply.Failure(kind);
    }

    private NetworkCallResult<T> Refused<T>(Guid accountId, string route, string label)
    {
        logger.LogWarning("Mastodon call {Route} for source account {AccountId} was not sent: {Result}", route, accountId, label);
        return NetworkCallResult<T>.Fail(NetworkCallKind.Failed);
    }

    private NetworkCallResult<T> Unreadable<T>(Guid accountId, string route)
    {
        logger.LogWarning(
            "Mastodon call {Route} for source account {AccountId} ended: {Kind}", route, accountId, NetworkCallKind.Failed);
        return NetworkCallResult<T>.Fail(NetworkCallKind.Failed);
    }
}
