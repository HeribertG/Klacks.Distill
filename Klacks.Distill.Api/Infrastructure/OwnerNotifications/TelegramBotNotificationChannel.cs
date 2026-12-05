// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The owner's notification bot over plain HTTPS: the one implementation of <see cref="IOwnerNotificationChannel"/> and of
/// <see cref="IBotPairingReader"/>. Delivery takes no recipient; it reads the encrypted token and the paired chat from the stored
/// settings itself and sends only when the channel can carry a security alert (<see cref="OwnerNotificationReadiness.CanCarrySecurityAlert"/>:
/// in the local mode the switch must be on too; in the internet mode a working recipient is enough, because the switch cannot silence a
/// security alert there, and the dispatcher keeps the switch for every other message). Every address is built from <see cref="TelegramBotApiContract"/> and a
/// token that passed <see cref="BotTokenRule"/>. A call ends as an outcome, never as an exception, except a cancellation by the
/// caller; a network or body problem never escapes. A send whose fate is unknown is <c>Ambiguous</c>, never <c>NotSent</c>: only a
/// failure to resolve the host or to set up TLS, the private-network refusal, or a socket failure raised by the connect step itself
/// proves nothing left (a generic connection error may also be a connection that broke after the request was written), and a success
/// status with a body that cannot be read as an answer may have delivered the message. Answers are read within a cap, the body of a
/// refusal is read only for the flood wait and is never returned or logged, and an inbound message is compared with the pairing
/// code and dropped. Logs name the outcome, the status and the exception type only.
/// </summary>
/// <param name="httpClientFactory">Creates the named bot client</param>
/// <param name="settings">Holds the encrypted token, the paired chat and the channel state</param>
/// <param name="secretProtector">Decrypts the stored token</param>
/// <param name="deployment">Whether the installation runs in the internet mode</param>
/// <param name="logger">Receives the outcome of each call</param>
public sealed class TelegramBotNotificationChannel(
    IHttpClientFactory httpClientFactory,
    IOwnerNotificationSettingsRepository settings,
    ISecretProtector secretProtector,
    IOptions<DeploymentOptions> deployment,
    ILogger<TelegramBotNotificationChannel> logger) : IOwnerNotificationChannel, IBotPairingReader
{
    private const int ReadChunkBytes = 8192;
    private const int SingleUpdateLimit = 1;
    private const string UpdateIdProperty = "update_id";

    private static readonly JsonSerializerOptions JsonOptions = new() { MaxDepth = TelegramBotApiContract.MaxJsonDepth };
    private static readonly long LatestUnixSeconds = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    public async Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken)
    {
        var prepared = await PrepareSendAsync(text.Value, cancellationToken);
        if (prepared.Early is { } early)
        {
            return early;
        }

        using var request = prepared.Request!;
        if (cancellationToken.IsCancellationRequested)
        {
            return new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.NotSent, null);
        }

        var call = await CallAsync(request, isSend: true, TelegramBotApiContract.MaxResponseBytes, cancellationToken);
        var outcome = call.Outcome == OwnerNotificationDeliveryOutcome.Delivered ? SendAnswerOutcome(call.Body) : call.Outcome;
        logger.LogInformation("Owner notification delivery ended ({Outcome}, {StatusCode})", outcome, StatusOf(call));
        return new OwnerNotificationDelivery(outcome, call.RetryAfterSeconds);
    }

    public async Task<BotIdentity> CheckTokenAsync(string botToken, CancellationToken cancellationToken)
    {
        if (!BotTokenRule.IsValid(botToken))
        {
            return new BotIdentity(OwnerNotificationDeliveryOutcome.Refused, null);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, CallAddress(botToken, TelegramBotApiContract.GetMe));
        var call = await CallAsync(request, isSend: false, TelegramBotApiContract.MaxResponseBytes, cancellationToken);
        var identity = call.Outcome == OwnerNotificationDeliveryOutcome.Delivered
            ? Read<TelegramBotIdentityResult>(call.Body)
            : null;
        var userName = identity is { Ok: true } ? identity.Result?.UserName : null;
        var outcome = call.Outcome == OwnerNotificationDeliveryOutcome.Delivered && !BotUserNameRule.IsValid(userName)
            ? OwnerNotificationDeliveryOutcome.Refused
            : call.Outcome;

        logger.LogInformation("Owner notification bot identity check ended ({Outcome}, {StatusCode})", outcome, StatusOf(call));
        return new BotIdentity(outcome, outcome == OwnerNotificationDeliveryOutcome.Delivered ? userName : null);
    }

    public async Task<BotPairingUpdatesRead> ReadStartUpdatesAsync(
        string botToken, long offset, string code, DateTime notBeforeUtc, CancellationToken cancellationToken)
    {
        if (!BotTokenRule.IsValid(botToken) || string.IsNullOrEmpty(code))
        {
            return new BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome.Refused, offset, null);
        }

        var page = await ReadUpdatesPageAsync(botToken, offset, TelegramBotApiContract.UpdatesLimit, cancellationToken);
        if (page.NeedsSingleRead)
        {
            page = await ReadUpdatesPageAsync(botToken, offset, SingleUpdateLimit, cancellationToken);
            if (page.NeedsSingleRead)
            {
                logger.LogWarning("Owner notification bot updates read skipped one unreadable update");
                return new BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome.Delivered, SkipOffset(offset, page.Body), null);
            }
        }

        if (page.Outcome != OwnerNotificationDeliveryOutcome.Delivered)
        {
            return new BotPairingUpdatesRead(page.Outcome, offset, null);
        }

        var answer = page.Answer;
        var expected = Encoding.UTF8.GetBytes(TelegramBotApiContract.StartCommandPrefix + code);
        var notBeforeUnix = new DateTimeOffset(DateTime.SpecifyKind(notBeforeUtc, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var nextOffset = offset;
        BotPairingCandidate? candidate = null;
        foreach (var update in answer!.Result!)
        {
            nextOffset = Math.Max(nextOffset, update.UpdateId == long.MaxValue ? long.MaxValue : update.UpdateId + 1);
            if (candidate is null && update.Message is { Chat.Id: var chatId } message && IsStartWithCode(message, expected, notBeforeUnix))
            {
                candidate = new BotPairingCandidate(chatId, DateTimeOffset.FromUnixTimeSeconds(message.Date).UtcDateTime);
            }
        }

        return new BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome.Delivered, nextOffset, candidate);
    }

    private async Task<PreparedSend> PrepareSendAsync(string messageText, CancellationToken cancellationToken)
    {
        try
        {
            var setting = await settings.GetAsync(cancellationToken);
            if (!OwnerNotificationReadiness.CanCarrySecurityAlert(setting, deployment.Value.IsInternet))
            {
                return PreparedSend.Stop(OwnerNotificationDeliveryOutcome.Refused);
            }

            var botToken = secretProtector.Unprotect(setting.ProtectedBotToken!);
            if (!BotTokenRule.IsValid(botToken))
            {
                return PreparedSend.Stop(OwnerNotificationDeliveryOutcome.Refused);
            }

            var body = new TelegramBotSendBody(setting.ChatId!.Value, messageText, new TelegramBotLinkPreviewOptions(IsDisabled: true));
            return new PreparedSend(
                null,
                new HttpRequestMessage(HttpMethod.Post, CallAddress(botToken, TelegramBotApiContract.SendMessage)) { Content = JsonContent.Create(body) });
        }
        catch (CryptographicException)
        {
            return PreparedSend.Stop(OwnerNotificationDeliveryOutcome.TokenRejected);
        }
        catch (Exception exception)
        {
            logger.LogWarning("Owner notification delivery could not be prepared ({ExceptionType})", exception.GetType().Name);
            return PreparedSend.Stop(OwnerNotificationDeliveryOutcome.NotSent);
        }
    }

    private static bool IsStartWithCode(TelegramBotMessage message, byte[] expected, long notBeforeUnix) =>
        message is { Chat: { } chat, From: { } sender, Text: { } text }
        && string.Equals(chat.Type, TelegramBotApiContract.PrivateChatType, StringComparison.Ordinal)
        && chat.Id == sender.Id
        && !sender.IsBot
        && message.Date >= notBeforeUnix
        && message.Date <= LatestUnixSeconds
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(text), expected);

    private static string CallAddress(string botToken, string method) => TelegramBotApiContract.BaseUrl + botToken + TelegramBotApiContract.PathSeparator + method;

    private static string UpdatesAddress(string botToken, long offset, int limit) =>
        CallAddress(botToken, TelegramBotApiContract.GetUpdates)
        + TelegramBotApiContract.QueryMark + TelegramBotApiContract.OffsetKey + TelegramBotApiContract.QueryAssign + offset.ToString(CultureInfo.InvariantCulture)
        + TelegramBotApiContract.QueryJoin + TelegramBotApiContract.LimitKey + TelegramBotApiContract.QueryAssign + limit.ToString(CultureInfo.InvariantCulture)
        + TelegramBotApiContract.QueryJoin + TelegramBotApiContract.TimeoutKey + TelegramBotApiContract.QueryAssign + TelegramBotApiContract.UpdatesTimeoutSeconds.ToString(CultureInfo.InvariantCulture)
        + TelegramBotApiContract.QueryJoin + TelegramBotApiContract.AllowedUpdatesKey + TelegramBotApiContract.QueryAssign + Uri.EscapeDataString(TelegramBotApiContract.AllowedUpdatesValue);

    private static int? StatusOf(TelegramBotCallResult call) => call.Status is { } status ? (int)status : null;

    private async Task<UpdatesPage> ReadUpdatesPageAsync(string botToken, long offset, int limit, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, UpdatesAddress(botToken, offset, limit));
        var call = await CallAsync(request, isSend: false, TelegramBotApiContract.MaxUpdatesResponseBytes, cancellationToken);
        var answer = call.Outcome == OwnerNotificationDeliveryOutcome.Delivered
            ? Read<IReadOnlyList<TelegramBotUpdate>>(call.Body)
            : null;
        var tooLargeOrUnreadable = call.Status == HttpStatusCode.OK
            && (call.Outcome == OwnerNotificationDeliveryOutcome.Refused || (call.Outcome == OwnerNotificationDeliveryOutcome.Delivered && answer is null));
        var outcome = call.Outcome == OwnerNotificationDeliveryOutcome.Delivered && answer is not { Ok: true, Result: not null }
            ? OwnerNotificationDeliveryOutcome.Refused
            : call.Outcome;
        logger.LogInformation("Owner notification bot updates read ended ({Outcome}, {StatusCode})", outcome, StatusOf(call));
        return new UpdatesPage(outcome, answer, call.Body ?? call.LeadingBytes, tooLargeOrUnreadable);
    }

    private static long SkipOffset(long offset, byte[]? body) =>
        Math.Max(offset == long.MaxValue ? long.MaxValue : offset + 1, FirstUpdateId(body) is { } id && id < long.MaxValue ? id + 1 : offset);

    private static long? FirstUpdateId(byte[]? bytes)
    {
        if (bytes is null)
        {
            return null;
        }

        try
        {
            var reader = new Utf8JsonReader(
                bytes, isFinalBlock: false, new JsonReaderState(new JsonReaderOptions { MaxDepth = TelegramBotApiContract.MaxJsonDepth }));
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.PropertyName
                    && reader.CurrentDepth == TelegramBotApiContract.UpdateIdDepth
                    && reader.ValueTextEquals(UpdateIdProperty))
                {
                    return reader.Read() && reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var value) ? value : null;
                }
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static OwnerNotificationDeliveryOutcome SendAnswerOutcome(byte[]? body) => Read<JsonElement>(body)?.Ok switch
    {
        true => OwnerNotificationDeliveryOutcome.Delivered,
        false => OwnerNotificationDeliveryOutcome.Refused,
        _ => OwnerNotificationDeliveryOutcome.Ambiguous,
    };

    private async Task<TelegramBotCallResult> CallAsync(
        HttpRequestMessage request, bool isSend, long maxBodyBytes, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(TelegramBotApiContract.HttpClientName);
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Failed(exception, isSend ? OwnerNotificationDeliveryOutcome.Ambiguous : OwnerNotificationDeliveryOutcome.NotSent);
        }
        catch (TelegramBotRequestRefusedException exception)
        {
            return Failed(exception, OwnerNotificationDeliveryOutcome.Refused);
        }
        catch (HttpRequestException exception)
        {
            return Failed(
                exception,
                isSend && !ProvesNothingLeft(exception) ? OwnerNotificationDeliveryOutcome.Ambiguous : OwnerNotificationDeliveryOutcome.NotSent);
        }

        using (response)
        {
            using var bodyLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            bodyLimit.CancelAfter(client.Timeout);
            var outcome = TelegramBotOutcomeMapper.Map(response.StatusCode, isSend);
            if (outcome == OwnerNotificationDeliveryOutcome.Delivered)
            {
                return await AcceptedAsync(response, isSend, maxBodyBytes, bodyLimit.Token, cancellationToken);
            }

            var retryAfter = response.StatusCode == HttpStatusCode.TooManyRequests
                ? await RetryAfterAsync(response, bodyLimit.Token, cancellationToken)
                : null;
            return new TelegramBotCallResult(outcome, response.StatusCode, null, retryAfter);
        }
    }

    private async Task<TelegramBotCallResult> AcceptedAsync(
        HttpResponseMessage response, bool isSend, long maxBodyBytes, CancellationToken bodyToken, CancellationToken cancellationToken)
    {
        try
        {
            var read = await ReadBoundedAsync(response, maxBodyBytes, bodyToken);
            var outcome = read.Body is not null
                ? OwnerNotificationDeliveryOutcome.Delivered
                : isSend ? OwnerNotificationDeliveryOutcome.Ambiguous : OwnerNotificationDeliveryOutcome.Refused;
            return new TelegramBotCallResult(outcome, response.StatusCode, read.Body, null, read.Body is null ? read.Leading : null);
        }
        catch (Exception exception) when (IsBodyReadFailure(exception, cancellationToken))
        {
            logger.LogWarning("Owner notification bot answer could not be read ({ExceptionType})", exception.GetType().Name);
            return new TelegramBotCallResult(
                isSend ? OwnerNotificationDeliveryOutcome.Ambiguous : OwnerNotificationDeliveryOutcome.NotSent, response.StatusCode, null, null);
        }
    }

    private async Task<int?> RetryAfterAsync(HttpResponseMessage response, CancellationToken bodyToken, CancellationToken cancellationToken)
    {
        try
        {
            return RetryAfterOf((await ReadBoundedAsync(response, TelegramBotApiContract.MaxErrorBodyBytes, bodyToken)).Body);
        }
        catch (Exception exception) when (IsBodyReadFailure(exception, cancellationToken))
        {
            logger.LogWarning("Owner notification bot wait answer could not be read ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    private TelegramBotCallResult Failed(Exception exception, OwnerNotificationDeliveryOutcome outcome)
    {
        logger.LogWarning("Owner notification bot call failed ({ExceptionType})", exception.GetType().Name);
        return new TelegramBotCallResult(outcome, null, null, null);
    }

    private static bool IsBodyReadFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is IOException or HttpRequestException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    private static bool ProvesNothingLeft(HttpRequestException exception) =>
        exception.HttpRequestError is HttpRequestError.NameResolutionError or HttpRequestError.SecureConnectionError
        || exception.InnerException is PrivateNetworkAccessBlockedException or SocketException;

    private static async Task<BoundedRead> ReadBoundedAsync(HttpResponseMessage response, long maxBytes, CancellationToken cancellationToken)
    {
        var tooLarge = response.Content.Headers.ContentLength > maxBytes;
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        using var leading = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (leading.Length < TelegramBotApiContract.LeadingBytes)
            {
                leading.Write(chunk, 0, (int)Math.Min(read, TelegramBotApiContract.LeadingBytes - leading.Length));
            }

            if (tooLarge && leading.Length >= TelegramBotApiContract.LeadingBytes)
            {
                break;
            }

            if (!tooLarge && buffer.Length + read > maxBytes)
            {
                tooLarge = true;
                if (leading.Length >= TelegramBotApiContract.LeadingBytes)
                {
                    break;
                }
            }

            if (!tooLarge)
            {
                buffer.Write(chunk, 0, read);
            }
        }

        return tooLarge ? new BoundedRead(null, leading.ToArray()) : new BoundedRead(buffer.ToArray(), leading.ToArray());
    }

    private static int? RetryAfterOf(byte[]? body) =>
        Read<JsonElement>(body)?.Parameters?.RetryAfter is { } seconds and >= 0 ? seconds : null;

    private static TelegramBotAnswer<T>? Read<T>(byte[]? body)
    {
        if (body is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<TelegramBotAnswer<T>>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record PreparedSend(OwnerNotificationDelivery? Early, HttpRequestMessage? Request)
    {
        internal static PreparedSend Stop(OwnerNotificationDeliveryOutcome outcome) => new(new OwnerNotificationDelivery(outcome, null), null);

        public override string ToString() => nameof(PreparedSend);
    }

    private sealed record BoundedRead(byte[]? Body, byte[] Leading)
    {
        public override string ToString() => nameof(BoundedRead);
    }

    private sealed record UpdatesPage(
        OwnerNotificationDeliveryOutcome Outcome, TelegramBotAnswer<IReadOnlyList<TelegramBotUpdate>>? Answer, byte[]? Body, bool NeedsSingleRead)
    {
        public override string ToString() => $"{nameof(UpdatesPage)} {Outcome}";
    }
}
