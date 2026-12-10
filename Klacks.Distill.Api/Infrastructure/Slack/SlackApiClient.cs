// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// The only way Distill talks to Slack: seven read methods (<see cref="SlackApiMethods.ReadMethods"/>), each a POST to the fixed API host
/// with the user token in the <c>Authorization</c> header and the arguments as a form, never in the address. Any other method is
/// refused before anything is sent; a token that is not a well-formed user token (<see cref="SlackTokenRules.IsUserToken"/>) is never
/// sent and ends like a refused token. Every call waits for its turn (<see cref="ISlackRequestPacer"/>). Slack's answer becomes a
/// <see cref="SlackCallKind"/>: <c>ok</c>, rate limited (HTTP 429 or <c>ratelimited</c>; a <c>Retry-After</c> of at most 30 seconds
/// is waited for once and the call repeated), sign-in required, missing scope, search unavailable, conversation gone, or failed (any
/// other error, another HTTP status, a network failure, a timeout or an unreadable answer). A failure is a result, never an exception;
/// only a cancellation by the caller propagates. Log lines carry the method, the account id, the kind and either a known Slack error
/// code or "other"; never the token, a body or a message text.
/// The client is the trust boundary for Slack's data: a conversation id, channel id or timestamp outside Slack's alphabet drops its
/// item, a thread timestamp that is not a timestamp drops its message, a malformed user id becomes null, a malformed bot id makes the
/// message anonymous (never a person, and without its bot name), a malformed partner id becomes null, an empty user of a search match
/// counts as no user, and every name (also the bot name a message carries: <c>bot_profile.name</c>, else <c>username</c>) goes through
/// <see cref="TextSanitizer.CleanName"/> with its cap; a carried bot name with Slack markup or an id-shaped word counts as no name
/// (<see cref="SlackBotNameRule"/>). Every dropped or neutralised item is counted on its page.
/// </summary>
/// <param name="httpClientFactory">Creates the named client without redirects and with a timeout</param>
/// <param name="pacer">Spaces the calls and performs the one retry wait</param>
/// <param name="logger">Logs failures without content</param>
public sealed class SlackApiClient(IHttpClientFactory httpClientFactory, ISlackRequestPacer pacer, ILogger<SlackApiClient> logger)
{
    private const string NotAllowedMessage = "This Slack method is not on the read-only allow-list.";
    private static readonly Uri BaseUri = new(SlackApiConstants.BaseAddress);

    private static readonly HashSet<string> KnownErrors = new(StringComparer.Ordinal)
    {
        SlackApiConstants.InvalidAuthError, SlackApiConstants.TokenRevokedError, SlackApiConstants.AccountInactiveError,
        SlackApiConstants.NotAuthedError, SlackApiConstants.MissingScopeError, SlackApiConstants.RateLimitedError,
        SlackApiConstants.EnterpriseIsRestrictedError, SlackApiConstants.NotInChannelError, SlackApiConstants.ChannelNotFoundError,
        SlackApiConstants.ThreadNotFoundError,
    };

    public async Task<SlackCallResult<SlackIdentity>> AuthTestAsync(Guid accountId, string token, CancellationToken cancellationToken)
    {
        using var reply = await CallAsync(accountId, token, SlackApiMethods.AuthTest, new Dictionary<string, string>(), cancellationToken);
        if (reply.Body is null)
        {
            return SlackCallResult<SlackIdentity>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var root = reply.Body.RootElement;
        var teamId = ReadString(root, SlackApiConstants.TeamIdProperty);
        var userId = ReadString(root, SlackApiConstants.UserIdProperty);
        if (!ChatMessageId.IsSlackId(teamId) || !ChatMessageId.IsSlackId(userId))
        {
            return SlackCallResult<SlackIdentity>.Fail(SlackCallKind.Failed);
        }

        var workspaceUrl = SlackWorkspaceUrlRule.Normalize(ReadString(root, SlackApiConstants.UrlProperty));
        return SlackCallResult<SlackIdentity>.Ok(new SlackIdentity(
            teamId,
            TextSanitizer.CleanName(ReadString(root, SlackApiConstants.TeamProperty), FieldLimits.NameLength),
            userId,
            TextSanitizer.CleanName(ReadString(root, SlackApiConstants.UserProperty), FieldLimits.NameLength),
            DomainOf(workspaceUrl),
            workspaceUrl));
    }

    public async Task<SlackCallResult<SlackPage<SlackConversation>>> ListDirectConversationsAsync(
        Guid accountId, string token, string? cursor, int limit, CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, string>
        {
            [SlackApiConstants.TypesField] = SlackApiConstants.DirectConversationTypes,
            [SlackApiConstants.ExcludeArchivedField] = SlackApiConstants.TrueValue,
            [SlackApiConstants.LimitField] = Number(limit),
        };
        AddIfPresent(arguments, SlackApiConstants.CursorField, cursor);

        using var reply = await CallAsync(accountId, token, SlackApiMethods.UsersConversations, arguments, cancellationToken);
        if (reply.Body is null)
        {
            return SlackCallResult<SlackPage<SlackConversation>>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var root = reply.Body.RootElement;
        var conversations = new List<SlackConversation>();
        var malformed = 0;
        foreach (var channel in ArrayOf(root, SlackApiConstants.ChannelsProperty))
        {
            var id = ReadString(channel, SlackApiConstants.IdProperty);
            var isIm = ReadBool(channel, SlackApiConstants.IsImProperty);
            var isMpim = ReadBool(channel, SlackApiConstants.IsMpimProperty);
            if (!isIm && !isMpim)
            {
                continue;
            }

            if (!ChatMessageId.IsSlackId(id))
            {
                malformed++;
                continue;
            }

            var partner = isIm ? ReadString(channel, SlackApiConstants.UserProperty) : null;
            if (partner is not null && !ChatMessageId.IsSlackId(partner))
            {
                malformed++;
                partner = null;
            }

            conversations.Add(new SlackConversation(id, isMpim, partner));
        }

        return SlackCallResult<SlackPage<SlackConversation>>.Ok(new SlackPage<SlackConversation>(conversations, NextCursorOf(root), malformed));
    }

    public async Task<SlackCallResult<SlackPage<SlackMessage>>> HistoryAsync(
        Guid accountId, string token, string channelId, string oldestTs, string? cursor, int limit, CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, string>
        {
            [SlackApiConstants.ChannelField] = channelId,
            [SlackApiConstants.OldestField] = oldestTs,
            [SlackApiConstants.LimitField] = Number(limit),
        };
        AddIfPresent(arguments, SlackApiConstants.CursorField, cursor);
        return await ReadMessagesAsync(accountId, token, SlackApiMethods.ConversationsHistory, arguments, cancellationToken);
    }

    public async Task<SlackCallResult<SlackPage<SlackMessage>>> RepliesAsync(
        Guid accountId, string token, string channelId, string ts, string? oldestTs, int limit, string? cursor,
        CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, string>
        {
            [SlackApiConstants.ChannelField] = channelId,
            [SlackApiConstants.TsField] = ts,
            [SlackApiConstants.LimitField] = Number(limit),
        };
        AddIfPresent(arguments, SlackApiConstants.OldestField, oldestTs);
        AddIfPresent(arguments, SlackApiConstants.CursorField, cursor);
        return await ReadMessagesAsync(accountId, token, SlackApiMethods.ConversationsReplies, arguments, cancellationToken);
    }

    /// <summary>
    /// The <c>last_read</c> timestamp of one of the owner's direct or group conversations (<c>conversations.info</c>, feature F37):
    /// the newest message he has read there. An answer without it, or with a value outside Slack's timestamp alphabet, is a failure.
    /// Nothing else of the answer is read.
    /// </summary>
    public async Task<SlackCallResult<string>> ConversationLastReadAsync(
        Guid accountId, string token, string channelId, CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, string> { [SlackApiConstants.ChannelField] = channelId };
        using var reply = await CallAsync(accountId, token, SlackApiMethods.ConversationsInfo, arguments, cancellationToken);
        if (reply.Body is null)
        {
            return SlackCallResult<string>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var lastRead = ReadString(Child(reply.Body.RootElement, SlackApiConstants.ChannelProperty), SlackApiConstants.LastReadProperty);
        return lastRead is not null && ChatMessageId.IsTimestamp(lastRead)
            ? SlackCallResult<string>.Ok(lastRead)
            : SlackCallResult<string>.Fail(SlackCallKind.Failed);
    }

    public async Task<SlackCallResult<SlackSearchPage>> SearchMessagesAsync(
        Guid accountId, string token, string query, int page, int count, CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, string>
        {
            [SlackApiConstants.QueryField] = query,
            [SlackApiConstants.SortField] = SlackApiConstants.TimestampSort,
            [SlackApiConstants.SortDirectionField] = SlackApiConstants.AscendingSort,
            [SlackApiConstants.CountField] = Number(count),
            [SlackApiConstants.PageField] = Number(page),
        };

        using var reply = await CallAsync(accountId, token, SlackApiMethods.SearchMessages, arguments, cancellationToken);
        if (reply.Body is null)
        {
            return SlackCallResult<SlackSearchPage>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var messages = Child(reply.Body.RootElement, SlackApiConstants.MessagesProperty);
        var matches = new List<SlackSearchMatch>();
        var malformed = 0;
        foreach (var match in ArrayOf(messages, SlackApiConstants.MatchesProperty))
        {
            var channel = Child(match, SlackApiConstants.ChannelProperty);
            var channelId = ReadString(channel, SlackApiConstants.IdProperty);
            var ts = ReadString(match, SlackApiConstants.TsProperty);
            if (!ChatMessageId.IsSlackId(channelId) || ts is null || !ChatMessageId.IsTimestamp(ts))
            {
                malformed++;
                continue;
            }

            var userId = ReadString(match, SlackApiConstants.UserProperty) is { Length: > 0 } present ? present : null;
            if (userId is not null && !ChatMessageId.IsSlackId(userId))
            {
                malformed++;
                userId = null;
            }

            matches.Add(new SlackSearchMatch(
                channelId,
                TextSanitizer.CleanName(ReadString(channel, SlackApiConstants.NameProperty), SlackDefaults.MaxNameChars),
                ts,
                userId,
                ReadString(match, SlackApiConstants.TextProperty) ?? string.Empty));
        }

        var paging = Child(messages, SlackApiConstants.PagingProperty);
        var currentPage = ReadInt(paging, SlackApiConstants.PageProperty) ?? page;
        var pages = ReadInt(paging, SlackApiConstants.PagesProperty) ?? currentPage;
        return SlackCallResult<SlackSearchPage>.Ok(new SlackSearchPage(matches, currentPage, pages, malformed));
    }

    public async Task<SlackCallResult<string>> UserDisplayNameAsync(
        Guid accountId, string token, string userId, CancellationToken cancellationToken)
    {
        var info = await UserInfoAsync(accountId, token, userId, cancellationToken);
        return info.IsOk ? SlackCallResult<string>.Ok(info.Value.Name) : SlackCallResult<string>.Fail(info.Kind, info.RetryAfterSeconds);
    }

    public async Task<SlackCallResult<SlackUserInfo>> UserInfoAsync(
        Guid accountId, string token, string userId, CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, string> { [SlackApiConstants.UserField] = userId };
        using var reply = await CallAsync(accountId, token, SlackApiMethods.UsersInfo, arguments, cancellationToken);
        if (reply.Body is null)
        {
            return SlackCallResult<SlackUserInfo>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var user = Child(reply.Body.RootElement, SlackApiConstants.UserProperty);
        var profile = Child(user, SlackApiConstants.ProfileProperty);
        var name = new[]
            {
                ReadString(profile, SlackApiConstants.DisplayNameProperty),
                ReadString(profile, SlackApiConstants.RealNameProperty),
                ReadString(user, SlackApiConstants.RealNameProperty),
                ReadString(user, SlackApiConstants.NameProperty),
            }
            .Select(candidate => TextSanitizer.CleanName(candidate, SlackDefaults.MaxNameChars))
            .FirstOrDefault(candidate => candidate.Length > 0);
        return SlackCallResult<SlackUserInfo>.Ok(new SlackUserInfo(name ?? string.Empty, ReadBool(user, SlackApiConstants.IsBotProperty)));
    }

    internal async Task<SlackReply> CallAsync(
        Guid accountId, string token, string method, IReadOnlyDictionary<string, string> arguments, CancellationToken cancellationToken)
    {
        if (!SlackApiMethods.ReadMethods.Contains(method))
        {
            throw new InvalidOperationException(NotAllowedMessage);
        }

        if (!SlackTokenRules.IsUserToken(token))
        {
            logger.LogWarning(
                "Slack method {SlackMethod} for source account {AccountId} was not sent: the stored token is not a user token",
                method, accountId);
            return SlackReply.Failure(SlackCallKind.SignInRequired, null, SlackApiConstants.InvalidAuthError);
        }

        var reply = await SendOnceAsync(accountId, token, method, arguments, cancellationToken);
        if (reply.Kind == SlackCallKind.RateLimited
            && reply.RetryAfterSeconds is { } seconds
            && seconds <= SlackApiConstants.MaxRetryAfterWaitSeconds)
        {
            reply.Dispose();
            await pacer.DelayAsync(TimeSpan.FromSeconds(seconds), cancellationToken);
            reply = await SendOnceAsync(accountId, token, method, arguments, cancellationToken);
        }

        if (reply.Kind != SlackCallKind.Ok)
        {
            logger.LogWarning(
                "Slack method {SlackMethod} for source account {AccountId} ended: {SlackCallKind} ({SlackErrorCode})",
                method, accountId, reply.Kind, reply.ErrorCode);
        }

        return reply;
    }

    private async Task<SlackReply> SendOnceAsync(
        Guid accountId, string token, string method, IReadOnlyDictionary<string, string> arguments, CancellationToken cancellationToken)
    {
        await pacer.WaitTurnAsync(accountId, method, cancellationToken);
        using var client = httpClientFactory.CreateClient(SlackApiConstants.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(BaseUri, method))
        {
            Content = new FormUrlEncodedContent(arguments),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(SlackApiConstants.BearerScheme, token);
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return SlackReply.Failure(SlackCallKind.RateLimited, RetryAfterOf(response), SlackApiConstants.RateLimitedError);
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return SlackReply.Failure(SlackCallKind.Failed, null, SlackApiConstants.HttpStatusErrorPrefix + Number((int)response.StatusCode));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var body = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (body.RootElement.ValueKind == JsonValueKind.Object
                && body.RootElement.TryGetProperty(SlackApiConstants.OkProperty, out var ok)
                && ok.ValueKind == JsonValueKind.True)
            {
                return SlackReply.Success(body);
            }

            var error = ReadString(body.RootElement, SlackApiConstants.ErrorProperty);
            body.Dispose();
            var kind = KindOf(error);
            return SlackReply.Failure(
                kind,
                kind == SlackCallKind.RateLimited ? RetryAfterOf(response) : null,
                error is not null && KnownErrors.Contains(error) ? error : SlackApiConstants.OtherErrorLabel);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return SlackReply.Failure(SlackCallKind.Failed, null, exception.GetType().Name);
        }
    }

    private async Task<SlackCallResult<SlackPage<SlackMessage>>> ReadMessagesAsync(
        Guid accountId, string token, string method, IReadOnlyDictionary<string, string> arguments, CancellationToken cancellationToken)
    {
        using var reply = await CallAsync(accountId, token, method, arguments, cancellationToken);
        if (reply.Body is null)
        {
            return SlackCallResult<SlackPage<SlackMessage>>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var root = reply.Body.RootElement;
        var messages = new List<SlackMessage>();
        var malformed = 0;
        foreach (var message in ArrayOf(root, SlackApiConstants.MessagesProperty))
        {
            var ts = ReadString(message, SlackApiConstants.TsProperty);
            var threadTs = ReadString(message, SlackApiConstants.ThreadTsProperty);
            if (ts is null || !ChatMessageId.IsTimestamp(ts) || (threadTs is not null && !ChatMessageId.IsTimestamp(threadTs)))
            {
                malformed++;
                continue;
            }

            var userId = ReadString(message, SlackApiConstants.UserProperty);
            var botId = ReadString(message, SlackApiConstants.BotIdProperty);
            var botName = BotNameOf(message);
            if ((userId is not null && !ChatMessageId.IsSlackId(userId)) || (botId is not null && !ChatMessageId.IsSlackId(botId)))
            {
                malformed++;
                userId = null;
                botId = null;
                botName = string.Empty;
            }

            messages.Add(new SlackMessage(
                ts,
                userId,
                ReadString(message, SlackApiConstants.TextProperty) ?? string.Empty,
                ReadString(message, SlackApiConstants.SubtypeProperty),
                botId,
                threadTs,
                ReadInt(message, SlackApiConstants.ReplyCountProperty) ?? 0,
                ReadString(ArrayOf(message, SlackApiConstants.FilesProperty).FirstOrDefault(), SlackApiConstants.MimeTypeProperty),
                botName));
        }

        var next = ReadBool(root, SlackApiConstants.HasMoreProperty) ? NextCursorOf(root) : null;
        return SlackCallResult<SlackPage<SlackMessage>>.Ok(new SlackPage<SlackMessage>(messages, next, malformed));
    }

    private static string BotNameOf(JsonElement message) =>
        new[]
            {
                ReadString(Child(message, SlackApiConstants.BotProfileProperty), SlackApiConstants.NameProperty),
                ReadString(message, SlackApiConstants.UsernameProperty),
            }
            .Select(candidate => SlackBotNameRule.Usable(TextSanitizer.CleanName(candidate, SlackDefaults.MaxNameChars)))
            .FirstOrDefault(candidate => candidate.Length > 0) ?? string.Empty;

    private static SlackCallKind KindOf(string? error) => error switch
    {
        SlackApiConstants.InvalidAuthError or SlackApiConstants.TokenRevokedError or SlackApiConstants.AccountInactiveError
            or SlackApiConstants.NotAuthedError => SlackCallKind.SignInRequired,
        SlackApiConstants.MissingScopeError => SlackCallKind.MissingScope,
        SlackApiConstants.RateLimitedError => SlackCallKind.RateLimited,
        SlackApiConstants.EnterpriseIsRestrictedError => SlackCallKind.SearchUnavailable,
        SlackApiConstants.NotInChannelError or SlackApiConstants.ChannelNotFoundError or SlackApiConstants.ThreadNotFoundError
            => SlackCallKind.ConversationGone,
        _ => SlackCallKind.Failed,
    };

    private static int RetryAfterOf(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta is { } delta
            ? (int)Math.Ceiling(delta.TotalSeconds)
            : SlackApiConstants.DefaultRetryAfterSeconds;

    private static string? NextCursorOf(JsonElement root)
    {
        var cursor = ReadString(Child(root, SlackApiConstants.ResponseMetadataProperty), SlackApiConstants.NextCursorProperty);
        return string.IsNullOrEmpty(cursor) ? null : cursor;
    }

    private static string DomainOf(string? validatedWorkspaceUrl) =>
        validatedWorkspaceUrl is not null && Uri.TryCreate(validatedWorkspaceUrl, UriKind.Absolute, out var uri) ? uri.IdnHost : string.Empty;

    private static void AddIfPresent(Dictionary<string, string> arguments, string field, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            arguments[field] = value;
        }
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static JsonElement Child(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var child) ? child : default;

    private static IEnumerable<JsonElement> ArrayOf(JsonElement element, string name)
    {
        var child = Child(element, name);
        return child.ValueKind == JsonValueKind.Array ? child.EnumerateArray() : [];
    }

    private static string? ReadString(JsonElement element, string name)
    {
        var child = Child(element, name);
        return child.ValueKind == JsonValueKind.String ? child.GetString() : null;
    }

    private static bool ReadBool(JsonElement element, string name) => Child(element, name).ValueKind == JsonValueKind.True;

    private static int? ReadInt(JsonElement element, string name)
    {
        var child = Child(element, name);
        return child.ValueKind == JsonValueKind.Number && child.TryGetInt32(out var value) ? value : null;
    }

    internal sealed class SlackReply : IDisposable
    {
        private SlackReply(SlackCallKind kind, JsonDocument? body, int? retryAfterSeconds, string errorCode)
        {
            Kind = kind;
            Body = body;
            RetryAfterSeconds = retryAfterSeconds;
            ErrorCode = errorCode;
        }

        internal SlackCallKind Kind { get; }

        internal JsonDocument? Body { get; }

        internal int? RetryAfterSeconds { get; }

        internal string ErrorCode { get; }

        internal static SlackReply Success(JsonDocument body) => new(SlackCallKind.Ok, body, null, string.Empty);

        internal static SlackReply Failure(SlackCallKind kind, int? retryAfterSeconds, string errorCode) =>
            new(kind, null, retryAfterSeconds, errorCode);

        public void Dispose() => Body?.Dispose();
    }
}
