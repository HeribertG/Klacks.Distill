// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// The only way Distill talks to a Mastodon instance: four GET requests (<see cref="MastodonApiPaths.Templates"/>) on the owner's own
/// instance host, each with the access token in the <c>Authorization</c> header, never in the address. Every request passes the
/// allow-list (<see cref="MastodonApiPaths.AllowList"/>) before anything is sent; the host is validated again on every call
/// (<see cref="NetworkHostRule"/>, it must be exactly the normalised form) and a token that is not well-formed
/// (<see cref="MastodonTokenRules.IsToken"/>) is never sent and ends like a refused token. No URL from an answer is ever requested:
/// the <c>Link</c> header is not read, a redirect is a failure, and ids of the next request are validated
/// (<see cref="MastodonId"/>) and built into the address from the stored host. The answer must be JSON, at most
/// <see cref="MastodonApiConstants.MaxResponseBytes"/> bytes and <see cref="MastodonDefaults.MaxJsonDepth"/> levels deep.
/// The answer becomes a <see cref="MastodonCallKind"/>: ok, rate limited (429, with the numeric <c>Retry-After</c>), sign-in required
/// (401), forbidden (403), gone (404 on one notification), too large (a JSON answer over the size cap or nested deeper than the limit;
/// the caller may ask for less), or failed (any other status, a redirect, a network failure, a timeout, a refused private address, a
/// non-JSON or unreadable answer). The timeout of the named client also bounds the reading of the body (the client's own timeout
/// stops at the headers), so a host that stalls in the middle of an answer ends as a failure. A failure is a result, never an exception; only a
/// cancellation by the caller propagates. A 200 whose <c>X-RateLimit-Remaining</c> is 0 is used and marked
/// <see cref="MastodonCallResult{T}.LimitReached"/>. Log lines carry the route label, the account id, the kind and, for an exception,
/// its type name only; never the token, a host, an address, an id, a text or an exception message.
/// The client is the trust boundary for the instance's data (<see cref="MastodonNotificationMapper"/> for the list).
/// </summary>
/// <param name="httpClientFactory">Creates the named client without redirects, with a timeout and the private-address check</param>
/// <param name="logger">Logs failures without content</param>
public sealed class MastodonApiClient(IHttpClientFactory httpClientFactory, ILogger<MastodonApiClient> logger)
{
    private const char PathSeparator = '/';
    private const char QueryJoin = '&';
    private const char QueryAssign = '=';

    public async Task<MastodonCallResult<MastodonAppScopes>> AppScopesAsync(
        Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        using var reply = await GetAsync(
            accountId, MastodonApiConstants.AppRoute, host, token, MastodonApiPaths.AppVerify, [], cancellationToken);
        if (reply.Body is null)
        {
            return MastodonCallResult<MastodonAppScopes>.Fail(reply.Kind, reply.RetryAfterSeconds, reply.InsufficientScope);
        }

        var root = reply.Body.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Unreadable<MastodonAppScopes>(accountId, MastodonApiConstants.AppRoute);
        }

        return MastodonCallResult<MastodonAppScopes>.Ok(ScopesOf(root), reply.LimitReached);
    }

    public async Task<MastodonCallResult<MastodonIdentity>> VerifyAccountAsync(
        Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        using var reply = await GetAsync(
            accountId, MastodonApiConstants.MeRoute, host, token, MastodonApiPaths.AccountVerify, [], cancellationToken);
        if (reply.Body is null)
        {
            return MastodonCallResult<MastodonIdentity>.Fail(reply.Kind, reply.RetryAfterSeconds, reply.InsufficientScope);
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
        return MastodonCallResult<MastodonIdentity>.Ok(new MastodonIdentity(id, acct, displayName), reply.LimitReached);
    }

    public async Task<MastodonCallResult<MastodonNotificationPage>> ListMentionsAsync(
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
            return MastodonCallResult<MastodonNotificationPage>.Fail(reply.Kind, reply.RetryAfterSeconds, reply.InsufficientScope);
        }

        var root = reply.Body.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
        {
            return Unreadable<MastodonNotificationPage>(accountId, MastodonApiConstants.ListRoute);
        }

        return MastodonCallResult<MastodonNotificationPage>.Ok(PageOf(root, ownAccountId, host), reply.LimitReached);
    }

    public async Task<MastodonCallResult<AddressedNotification>> GetNotificationAsync(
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
            return MastodonCallResult<AddressedNotification>.Fail(reply.Kind, reply.RetryAfterSeconds, reply.InsufficientScope);
        }

        var item = MastodonNotificationMapper.Map(reply.Body.RootElement, ownAccountId, host, out var dropped);
        if (item is not null)
        {
            return MastodonCallResult<AddressedNotification>.Ok(item, reply.LimitReached);
        }

        return dropped
            ? Unreadable<AddressedNotification>(accountId, MastodonApiConstants.OneRoute)
            : MastodonCallResult<AddressedNotification>.Fail(MastodonCallKind.Gone);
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

    private async Task<Reply> GetAsync(
        Guid accountId, string route, string host, string token, string path, IReadOnlyList<KeyValuePair<string, string>> query,
        CancellationToken cancellationToken)
    {
        if (NetworkHostRule.Normalize(host) is not { } normalised || !string.Equals(normalised, host, StringComparison.Ordinal))
        {
            return NotSent(accountId, route, MastodonApiConstants.InvalidHostLabel, MastodonCallKind.Failed);
        }

        if (!MastodonTokenRules.IsToken(token))
        {
            return NotSent(accountId, route, MastodonApiConstants.InvalidTokenLabel, MastodonCallKind.SignInRequired);
        }

        var reply = await SendAsync(route, host, MastodonTokenRules.Normalize(token), path, query, cancellationToken);
        if (reply.Kind != MastodonCallKind.Ok)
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

    private async Task<Reply> SendAsync(
        string route, string host, string token, string path, IReadOnlyList<KeyValuePair<string, string>> query,
        CancellationToken cancellationToken)
    {
        MastodonApiPaths.AllowList.EnsureAllowed(HttpMethod.Get, path);
        using var client = httpClientFactory.CreateClient(MastodonApiConstants.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUri(host, path, query));
        request.Headers.Authorization = new AuthenticationHeaderValue(MastodonApiConstants.BearerScheme, token);
        request.Headers.Accept.ParseAdd(MediaTypeNames.Application.Json);
        request.Headers.UserAgent.ParseAdd(MastodonApiConstants.UserAgent);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            using var bodyLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            bodyLimit.CancelAfter(client.Timeout);
            return await ReadAsync(response, route, bodyLimit.Token);
        }
        catch (Exception exception) when (!(exception is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            return Reply.Failure(MastodonCallKind.Failed, exception.GetType().Name);
        }
    }

    private static async Task<Reply> ReadAsync(HttpResponseMessage response, string route, CancellationToken cancellationToken)
    {
        var status = response.StatusCode;
        if (status is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
        {
            return Reply.Failure(MastodonCallKind.Failed);
        }

        switch (status)
        {
            case HttpStatusCode.OK:
                break;
            case HttpStatusCode.Unauthorized:
                return Reply.Failure(MastodonCallKind.SignInRequired);
            case HttpStatusCode.Forbidden:
                return Reply.Failure(MastodonCallKind.Forbidden, insufficientScope: NamesInsufficientScope(response));
            case HttpStatusCode.TooManyRequests:
                return Reply.Failure(MastodonCallKind.RateLimited, retryAfterSeconds: RetryAfterOf(response));
            case HttpStatusCode.NotFound when route == MastodonApiConstants.OneRoute:
                return Reply.Failure(MastodonCallKind.Gone);
            default:
                return Reply.Failure(MastodonCallKind.Failed);
        }

        if (!string.Equals(response.Content.Headers.ContentType?.MediaType, MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase))
        {
            return Reply.Failure(MastodonCallKind.Failed);
        }

        if (response.Content.Headers.ContentLength > MastodonApiConstants.MaxResponseBytes)
        {
            return Reply.Failure(MastodonCallKind.TooLarge);
        }

        await using var buffer = await ReadBoundedAsync(response, cancellationToken);
        if (buffer is null)
        {
            return Reply.Failure(MastodonCallKind.TooLarge);
        }

        try
        {
            var body = await JsonDocument.ParseAsync(
                buffer, new JsonDocumentOptions { MaxDepth = MastodonDefaults.MaxJsonDepth }, cancellationToken);
            return Reply.Success(body, LimitReachedOf(response));
        }
        catch (JsonException) when (IsValidJson(buffer))
        {
            return Reply.Failure(MastodonCallKind.TooLarge);
        }
    }

    private static bool IsValidJson(MemoryStream buffer)
    {
        if (!buffer.TryGetBuffer(out var segment))
        {
            return false;
        }

        var reader = new Utf8JsonReader(segment, new JsonReaderOptions { MaxDepth = int.MaxValue });
        try
        {
            while (reader.Read())
            {
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static async Task<MemoryStream?> ReadBoundedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var buffer = new MemoryStream();
        var chunk = new byte[MastodonApiConstants.ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MastodonApiConstants.MaxResponseBytes)
            {
                await buffer.DisposeAsync();
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        buffer.Position = 0;
        return buffer;
    }

    private static bool NamesInsufficientScope(HttpResponseMessage response) =>
        response.Headers.NonValidated.TryGetValues(MastodonApiConstants.AuthenticateHeader, out var values)
        && values.Any(value => value.Contains(MastodonApiConstants.InsufficientScopeError, StringComparison.OrdinalIgnoreCase));

    private static bool LimitReachedOf(HttpResponseMessage response) =>
        response.Headers.TryGetValues(MastodonApiConstants.RemainingHeader, out var values)
        && int.TryParse(values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var remaining)
        && remaining == 0;

    private static int? RetryAfterOf(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta is { } delta ? (int)Math.Min(Math.Ceiling(delta.TotalSeconds), int.MaxValue) : null;

    private static Uri BuildUri(string host, string path, IReadOnlyList<KeyValuePair<string, string>> query) =>
        new UriBuilder(Uri.UriSchemeHttps, host)
        {
            Path = PathSeparator + path,
            Query = string.Join(
                QueryJoin, query.Select(pair => Uri.EscapeDataString(pair.Key) + QueryAssign + Uri.EscapeDataString(pair.Value))),
        }.Uri;

    private Reply NotSent(Guid accountId, string route, string label, MastodonCallKind kind)
    {
        logger.LogWarning("Mastodon call {Route} for source account {AccountId} was not sent: {Result}", route, accountId, label);
        return Reply.Failure(kind);
    }

    private MastodonCallResult<T> Refused<T>(Guid accountId, string route, string label)
    {
        logger.LogWarning("Mastodon call {Route} for source account {AccountId} was not sent: {Result}", route, accountId, label);
        return MastodonCallResult<T>.Fail(MastodonCallKind.Failed);
    }

    private MastodonCallResult<T> Unreadable<T>(Guid accountId, string route)
    {
        logger.LogWarning(
            "Mastodon call {Route} for source account {AccountId} ended: {Kind}", route, accountId, MastodonCallKind.Failed);
        return MastodonCallResult<T>.Fail(MastodonCallKind.Failed);
    }

    private sealed class Reply : IDisposable
    {
        private Reply(
            MastodonCallKind kind, JsonDocument? body, int? retryAfterSeconds, bool limitReached, bool insufficientScope, string? exceptionType)
        {
            Kind = kind;
            Body = body;
            RetryAfterSeconds = retryAfterSeconds;
            LimitReached = limitReached;
            InsufficientScope = insufficientScope;
            ExceptionType = exceptionType;
        }

        internal MastodonCallKind Kind { get; }

        internal JsonDocument? Body { get; }

        internal int? RetryAfterSeconds { get; }

        internal bool LimitReached { get; }

        internal bool InsufficientScope { get; }

        internal string? ExceptionType { get; }

        internal static Reply Success(JsonDocument body, bool limitReached) =>
            new(MastodonCallKind.Ok, body, null, limitReached, false, null);

        internal static Reply Failure(
            MastodonCallKind kind, string? exceptionType = null, int? retryAfterSeconds = null, bool insufficientScope = false) =>
            new(kind, null, retryAfterSeconds, false, insufficientScope, exceptionType);

        public void Dispose() => Body?.Dispose();
    }
}
