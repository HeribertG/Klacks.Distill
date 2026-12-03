// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// The only way Distill talks to a Misskey server: six POST requests (<see cref="MisskeyApiPaths"/>) on the owner's own server host.
/// Misskey reads are POST with a JSON body, so every request carries a body built here from a fixed record (never a dictionary): the
/// notification list always sends <c>markAsRead: false</c> and the three addressed types, the chat history never asks for rooms, and
/// the token travels only in the <c>Authorization: Bearer</c> header, never in a body or an address. The meta and the check route
/// are tokenless and never get an <c>Authorization</c> header; the check has no body at all. Every request passes the allow-list
/// (<see cref="MisskeyApiPaths.AllowList"/>) before anything is sent, and the named client's guard checks the host, the path and the
/// body again. Before that, the host (<see cref="NetworkHostRule"/>, exactly the normalised form), the token
/// (<see cref="MisskeyTokenRules"/>), the session (<see cref="MisskeySession"/>), every id (<see cref="MisskeyId"/>) and every limit
/// are validated, so a malformed value is a failed result and never an exception. No URL from an answer is ever requested: a
/// redirect is a failure, and the <c>uri</c> of the meta answer is only compared with the host. The answer is bounded by
/// <see cref="BoundedJsonResponse"/> with <see cref="MisskeyApiConstants.ClientOptions"/>: 401 is sign-in required, 403 forbidden,
/// 429 rate limited with the numeric <c>Retry-After</c> (only the meta probe reads a 404 as "not Misskey"); any other status (400 for an
/// unknown note and a 404 on every other route included), a redirect, a network
/// failure, a timeout and a non-JSON answer are failed. A failure is a result, never an exception; only a cancellation by the
/// caller propagates. The check answers Ok with a null value while the owner has not approved yet (<c>ok: false</c>, which Misskey
/// also answers after a refusal); <see cref="NetworkCallResult{T}.IsOk"/> is false for that result, so the caller tests
/// <see cref="NetworkCallResult{T}.Kind"/>. Log lines carry the route label, the account id, the kind and, for an exception, its
/// type name only; never the token, the host, the session, an id, a name or a text. The client is the trust boundary for the
/// server's data (<see cref="MisskeyNotificationMapper"/>, <see cref="MisskeyChatMapper"/>).
/// </summary>
/// <param name="httpClientFactory">Creates the named client without redirects, with a timeout, the guard and the private-address check</param>
/// <param name="options">The limits and headers of the Misskey client, registered under its client name</param>
/// <param name="logger">Logs failures without content</param>
public sealed class MisskeyApiClient(
    IHttpClientFactory httpClientFactory,
    [FromKeyedServices(MisskeyApiConstants.HttpClientName)] NetworkClientOptions options,
    ILogger<MisskeyApiClient> logger)
{
    private const char PathSeparator = '/';
    private static readonly JsonSerializerOptions BodyOptions = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>
    /// Asks the server about itself, without a token. Ok only for an answer that names a version and a <c>uri</c> on the same host.
    /// </summary>
    /// <param name="host">The normalised server host</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<NetworkCallResult<MisskeyServerInfo>> MetaAsync(string host, CancellationToken cancellationToken)
    {
        var (reply, info) = await ReadMetaAsync(host, cancellationToken);
        if (reply.Kind != NetworkCallKind.Ok)
        {
            return NetworkCallResult<MisskeyServerInfo>.Fail(
                reply.Kind == NetworkCallKind.Gone ? NetworkCallKind.Failed : reply.Kind, reply.RetryAfterSeconds);
        }

        return info is not null
            ? NetworkCallResult<MisskeyServerInfo>.Ok(info)
            : Unreadable<MisskeyServerInfo>(Guid.Empty, MisskeyApiConstants.MetaRoute);
    }

    /// <summary>
    /// Probes whether the host is a Misskey server that accepts a bearer token, with the tokenless meta route. No answer (a network
    /// failure, a server error, a redirect, a non-JSON answer) is unavailable and a 429 is rate limited with its seconds; a 404 (the
    /// host has no meta route), a JSON answer without a version or without a <c>uri</c> on the same host is not Misskey; a version
    /// that parses and is below
    /// <see cref="MisskeyVersionRule.MinimumBearerVersion"/> is too old (an unparsable version of a fork is accepted).
    /// </summary>
    /// <param name="host">The normalised server host</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<MisskeyProbe> ProbeAsync(string host, CancellationToken cancellationToken)
    {
        var (reply, info) = await ReadMetaAsync(host, cancellationToken);
        switch (reply.Kind)
        {
            case NetworkCallKind.Ok:
                break;
            case NetworkCallKind.RateLimited:
                return new MisskeyProbe(MisskeyProbeKind.RateLimited, RetryAfterSeconds: reply.RetryAfterSeconds);
            case NetworkCallKind.Gone:
                logger.LogInformation("Misskey call {Route} found no Misskey server", MisskeyApiConstants.MetaRoute);
                return new MisskeyProbe(MisskeyProbeKind.NotMisskey);
            default:
                return new MisskeyProbe(MisskeyProbeKind.Unavailable);
        }

        if (info is null)
        {
            logger.LogInformation("Misskey call {Route} found no Misskey server", MisskeyApiConstants.MetaRoute);
            return new MisskeyProbe(MisskeyProbeKind.NotMisskey);
        }

        return MisskeyVersionRule.IsTooOld(info.Version)
            ? new MisskeyProbe(MisskeyProbeKind.TooOld)
            : new MisskeyProbe(MisskeyProbeKind.Ok, info.Name);
    }

    /// <summary>
    /// Asks the server whether the owner approved a MiAuth session, without a token. The server hands the token out once.
    /// </summary>
    /// <param name="host">The normalised server host</param>
    /// <param name="session">The lower-case UUID the session was started with</param>
    /// <param name="cancellationToken">Cancels the call</param>
    /// <returns>Ok with a null value while nothing was approved; Ok with the answer once; Failed for any other answer</returns>
    internal async Task<NetworkCallResult<MisskeyCheckAnswer?>> CheckAsync(string host, string session, CancellationToken cancellationToken)
    {
        if (!MisskeySession.IsSession(session))
        {
            return Refused<MisskeyCheckAnswer?>(Guid.Empty, MisskeyApiConstants.CheckRoute, MisskeyApiConstants.InvalidSessionLabel);
        }

        using var reply = await PostAsync(
            Guid.Empty, MisskeyApiConstants.CheckRoute, host, MisskeyApiPaths.CheckPath(session), null, null, cancellationToken);
        if (reply.Body is null)
        {
            return Failed<MisskeyCheckAnswer?>(reply);
        }

        var root = reply.Body.RootElement;
        if (MastodonJsonReader.Child(root, MisskeyApiConstants.OkProperty).ValueKind == JsonValueKind.False)
        {
            return NetworkCallResult<MisskeyCheckAnswer?>.Ok(null);
        }

        return CheckAnswerOf(root) is { } answer
            ? NetworkCallResult<MisskeyCheckAnswer?>.Ok(answer)
            : Unreadable<MisskeyCheckAnswer?>(Guid.Empty, MisskeyApiConstants.CheckRoute);
    }

    /// <summary>
    /// Reads one page of the addressed notifications, without marking anything read.
    /// </summary>
    /// <param name="accountId">The account the call is made for (log lines only)</param>
    /// <param name="host">The normalised server host</param>
    /// <param name="token">The plain access token</param>
    /// <param name="sinceId">Only notifications after this id, or null; a server may answer them oldest first</param>
    /// <param name="untilId">Only notifications before this id, or null; sent together with <paramref name="sinceId"/> only to walk a
    /// server that answers newest first</param>
    /// <param name="limit">The page size, <see cref="MisskeyDefaults.ProbeLimit"/> or <see cref="MisskeyDefaults.PageSize"/></param>
    /// <param name="ownUserId">The owner's user id on the server; notes of his own are noise</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<NetworkCallResult<MisskeyNotificationPage>> ListAsync(
        Guid accountId, string host, string token, string? sinceId, string? untilId, int limit, string ownUserId,
        CancellationToken cancellationToken)
    {
        if ((sinceId is not null && !MisskeyId.IsId(sinceId)) || (untilId is not null && !MisskeyId.IsId(untilId)))
        {
            return Refused<MisskeyNotificationPage>(accountId, MisskeyApiConstants.ListRoute, MisskeyApiConstants.InvalidIdLabel);
        }

        if (limit != MisskeyDefaults.ProbeLimit && limit != MisskeyDefaults.PageSize)
        {
            return Refused<MisskeyNotificationPage>(accountId, MisskeyApiConstants.ListRoute, MisskeyApiConstants.InvalidLimitLabel);
        }

        using var reply = await PostAsync(
            accountId, MisskeyApiConstants.ListRoute, host, MisskeyApiPaths.Notifications,
            Serialize(new ListBody(limit, sinceId, untilId)), token, cancellationToken);
        if (reply.Body is null)
        {
            return Failed<MisskeyNotificationPage>(reply);
        }

        return MisskeyNotificationMapper.MapPage(reply.Body.RootElement, ownUserId) is { } page
            ? NetworkCallResult<MisskeyNotificationPage>.Ok(page)
            : Unreadable<MisskeyNotificationPage>(accountId, MisskeyApiConstants.ListRoute);
    }

    /// <summary>
    /// Reads the newest message of each 1:1 chat partner, without marking any conversation read.
    /// </summary>
    /// <param name="accountId">The account the call is made for (log lines only)</param>
    /// <param name="host">The normalised server host</param>
    /// <param name="token">The plain access token</param>
    /// <param name="limit">The number of partners, <see cref="MisskeyDefaults.ProbeLimit"/> or <see cref="MisskeyDefaults.ChatPartnerLimit"/></param>
    /// <param name="ownUserId">The owner's user id on the server; his own messages are noise</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<NetworkCallResult<MisskeyChatPage>> ChatHistoryAsync(
        Guid accountId, string host, string token, int limit, string ownUserId, CancellationToken cancellationToken)
    {
        if (limit != MisskeyDefaults.ProbeLimit && limit != MisskeyDefaults.ChatPartnerLimit)
        {
            return Refused<MisskeyChatPage>(accountId, MisskeyApiConstants.ChatRoute, MisskeyApiConstants.InvalidLimitLabel);
        }

        using var reply = await PostAsync(
            accountId, MisskeyApiConstants.ChatRoute, host, MisskeyApiPaths.ChatHistory, Serialize(new ChatHistoryBody(limit)), token,
            cancellationToken);
        if (reply.Body is null)
        {
            return Failed<MisskeyChatPage>(reply);
        }

        return MisskeyChatMapper.MapPage(reply.Body.RootElement, ownUserId) is { } page
            ? NetworkCallResult<MisskeyChatPage>.Ok(page)
            : Unreadable<MisskeyChatPage>(accountId, MisskeyApiConstants.ChatRoute);
    }

    /// <summary>
    /// Reads one note again. Ok with the note as an addressed notification (its own id is both ids); Failed for an unknown note (the
    /// server answers 400), for an answer about another note, for a note of the owner himself and for a malformed note.
    /// </summary>
    /// <param name="accountId">The account the call is made for (log lines only)</param>
    /// <param name="host">The normalised server host</param>
    /// <param name="token">The plain access token</param>
    /// <param name="ownUserId">The owner's user id on the server</param>
    /// <param name="noteId">The note id</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<NetworkCallResult<AddressedNotification>> NoteAsync(
        Guid accountId, string host, string token, string ownUserId, string noteId, CancellationToken cancellationToken)
    {
        if (!MisskeyId.IsId(noteId))
        {
            return Refused<AddressedNotification>(accountId, MisskeyApiConstants.NoteRoute, MisskeyApiConstants.InvalidIdLabel);
        }

        using var reply = await PostAsync(
            accountId, MisskeyApiConstants.NoteRoute, host, MisskeyApiPaths.NoteShow, Serialize(new NoteBody(noteId)), token,
            cancellationToken);
        if (reply.Body is null)
        {
            return Failed<AddressedNotification>(reply);
        }

        var item = MisskeyNotificationMapper.MapNote(reply.Body.RootElement, ownUserId, out _);
        return item is not null && string.Equals(item.Id, noteId, StringComparison.Ordinal)
            ? NetworkCallResult<AddressedNotification>.Ok(item)
            : Unreadable<AddressedNotification>(accountId, MisskeyApiConstants.NoteRoute);
    }

    /// <summary>
    /// Reads one chat message again, without marking the conversation read. Ok with the message; Failed for an unknown message, for
    /// an answer about another message, for a message of the owner himself, for a room message and for a malformed message.
    /// </summary>
    /// <param name="accountId">The account the call is made for (log lines only)</param>
    /// <param name="host">The normalised server host</param>
    /// <param name="token">The plain access token</param>
    /// <param name="ownUserId">The owner's user id on the server</param>
    /// <param name="messageId">The chat message id</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<NetworkCallResult<AddressedNotification>> ChatMessageAsync(
        Guid accountId, string host, string token, string ownUserId, string messageId, CancellationToken cancellationToken)
    {
        if (!MisskeyId.IsId(messageId))
        {
            return Refused<AddressedNotification>(accountId, MisskeyApiConstants.MessageRoute, MisskeyApiConstants.InvalidIdLabel);
        }

        using var reply = await PostAsync(
            accountId, MisskeyApiConstants.MessageRoute, host, MisskeyApiPaths.ChatMessageShow, Serialize(new MessageBody(messageId)), token,
            cancellationToken);
        if (reply.Body is null)
        {
            return Failed<AddressedNotification>(reply);
        }

        var item = MisskeyChatMapper.Map(reply.Body.RootElement, ownUserId, out _);
        return item is not null && string.Equals(item.Id, messageId, StringComparison.Ordinal)
            ? NetworkCallResult<AddressedNotification>.Ok(item)
            : Unreadable<AddressedNotification>(accountId, MisskeyApiConstants.MessageRoute);
    }

    private async Task<(MetaReply Reply, MisskeyServerInfo? Info)> ReadMetaAsync(string host, CancellationToken cancellationToken)
    {
        using var reply = await PostAsync(
            Guid.Empty, MisskeyApiConstants.MetaRoute, host, MisskeyApiPaths.Meta, Serialize(new MetaBody()), null, cancellationToken,
            notFoundIsGone: true);
        if (reply.Body is null)
        {
            return (new MetaReply(reply.Kind == NetworkCallKind.Ok ? NetworkCallKind.Failed : reply.Kind, reply.RetryAfterSeconds), null);
        }

        return (new MetaReply(NetworkCallKind.Ok, null), ServerInfoOf(reply.Body.RootElement, host));
    }

    private static NetworkCallResult<T> Failed<T>(NetworkReply reply) =>
        NetworkCallResult<T>.Fail(reply.Kind, reply.RetryAfterSeconds);

    private static string Serialize<T>(T body) => JsonSerializer.Serialize(body, BodyOptions);

    private static MisskeyServerInfo? ServerInfoOf(JsonElement root, string host)
    {
        var version = MastodonJsonReader.ReadString(root, MisskeyApiConstants.VersionProperty);
        if (version is null
            || version.Length > MisskeyApiConstants.MaxVersionChars
            || !IsOwnServerUri(MastodonJsonReader.ReadString(root, MisskeyApiConstants.UriProperty), host))
        {
            return null;
        }

        var name = TextSanitizer.CleanName(
            MastodonJsonReader.ReadString(root, MisskeyApiConstants.DisplayNameProperty), MisskeyApiConstants.MaxServerNameChars);
        return new MisskeyServerInfo(name, TextSanitizer.CleanName(version, MisskeyApiConstants.MaxVersionChars));
    }

    private static bool IsOwnServerUri(string? uri, string host) =>
        uri is not null
        && Uri.TryCreate(uri, UriKind.Absolute, out var parsed)
        && string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
        && string.Equals(parsed.IdnHost, host, StringComparison.OrdinalIgnoreCase);

    private static MisskeyCheckAnswer? CheckAnswerOf(JsonElement root)
    {
        var token = MastodonJsonReader.ReadString(root, MisskeyApiConstants.TokenProperty);
        var user = MastodonJsonReader.Child(root, MisskeyApiConstants.UserProperty);
        var userId = MastodonJsonReader.ReadString(user, MisskeyApiConstants.IdProperty);
        var userName = TextSanitizer.CleanName(MastodonJsonReader.ReadString(user, MisskeyApiConstants.UserNameProperty), FieldLimits.NameLength);
        if (MastodonJsonReader.Child(root, MisskeyApiConstants.OkProperty).ValueKind != JsonValueKind.True
            || !MisskeyTokenRules.IsToken(token)
            || !MisskeyId.IsId(userId)
            || userName.Length == 0
            || MastodonJsonReader.Child(user, MisskeyApiConstants.HostProperty).ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
        {
            return null;
        }

        return new MisskeyCheckAnswer(token, userId, userName);
    }

    private async Task<NetworkReply> PostAsync(
        Guid accountId, string route, string host, string path, string? json, string? token, CancellationToken cancellationToken,
        bool notFoundIsGone = false)
    {
        if (NetworkHostRule.Normalize(host) is not { } normalised || !string.Equals(normalised, host, StringComparison.Ordinal))
        {
            return NotSent(accountId, route, MisskeyApiConstants.InvalidHostLabel, NetworkCallKind.Failed);
        }

        if (token is not null && !MisskeyTokenRules.IsToken(token))
        {
            return NotSent(accountId, route, MisskeyApiConstants.InvalidTokenLabel, NetworkCallKind.SignInRequired);
        }

        MisskeyApiPaths.AllowList.EnsureAllowed(HttpMethod.Post, path);
        using var client = httpClientFactory.CreateClient(MisskeyApiConstants.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUri(host, path));
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(MisskeyApiConstants.BearerScheme, token);
        }

        var reply = await BoundedJsonResponse.SendAsync(client, request, notFoundIsGone, options, cancellationToken);
        NetworkCallLog.EndedIfFailed(logger, route, accountId, reply);
        return reply;
    }

    private static Uri BuildUri(string host, string path) =>
        new UriBuilder(Uri.UriSchemeHttps, host) { Path = PathSeparator + path }.Uri;

    private NetworkReply NotSent(Guid accountId, string route, string label, NetworkCallKind kind)
    {
        logger.LogWarning("Misskey call {Route} for source account {AccountId} was not sent: {Result}", route, accountId, label);
        return NetworkReply.Failure(kind);
    }

    private NetworkCallResult<T> Refused<T>(Guid accountId, string route, string label)
    {
        logger.LogWarning("Misskey call {Route} for source account {AccountId} was not sent: {Result}", route, accountId, label);
        return NetworkCallResult<T>.Fail(NetworkCallKind.Failed);
    }

    private NetworkCallResult<T> Unreadable<T>(Guid accountId, string route)
    {
        logger.LogWarning(
            "Misskey call {Route} for source account {AccountId} ended: {Kind}", route, accountId, NetworkCallKind.Failed);
        return NetworkCallResult<T>.Fail(NetworkCallKind.Failed);
    }

    private sealed record MetaReply(NetworkCallKind Kind, int? RetryAfterSeconds);

    private sealed record MetaBody
    {
        [JsonPropertyName(MisskeyApiConstants.DetailField)]
        public bool Detail => false;
    }

    private sealed record ListBody(
        [property: JsonPropertyName(MisskeyApiConstants.LimitField)] int Limit,
        [property: JsonPropertyName(MisskeyApiConstants.SinceIdField)] string? SinceId,
        [property: JsonPropertyName(MisskeyApiConstants.UntilIdField)] string? UntilId)
    {
        [JsonPropertyName(MisskeyApiConstants.MarkAsReadField)]
        public bool MarkAsRead => false;

        [JsonPropertyName(MisskeyApiConstants.IncludeTypesField)]
        public IReadOnlyList<string> IncludeTypes => MisskeyNotificationTypes.Addressed;
    }

    private sealed record ChatHistoryBody([property: JsonPropertyName(MisskeyApiConstants.LimitField)] int Limit)
    {
        [JsonPropertyName(MisskeyApiConstants.RoomField)]
        public bool Room => false;
    }

    private sealed record NoteBody([property: JsonPropertyName(MisskeyApiConstants.NoteIdField)] string NoteId);

    private sealed record MessageBody([property: JsonPropertyName(MisskeyApiConstants.MessageIdField)] string MessageId);
}
