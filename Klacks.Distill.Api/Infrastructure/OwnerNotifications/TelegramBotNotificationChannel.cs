// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The owner's notification bot over plain HTTPS: the one implementation of <see cref="IOwnerNotificationChannel"/> and of
/// <see cref="IBotPairingReader"/>. Delivery takes no recipient; it reads the encrypted token and the paired chat from the stored
/// settings itself and sends only when the channel is ready. Every address is built from <see cref="TelegramBotApiContract"/> and a
/// token that passed <see cref="BotTokenRule"/>. A call ends as an outcome, never as an exception, except a cancellation by the
/// caller. Answers are read within a cap, the body of a refusal is read only for the flood wait and is never returned or logged,
/// and an inbound message is compared with the pairing code and dropped. Logs name the outcome, the status and the exception type
/// only.
/// </summary>
/// <param name="httpClientFactory">Creates the named bot client</param>
/// <param name="settings">Holds the encrypted token, the paired chat and the channel state</param>
/// <param name="secretProtector">Decrypts the stored token</param>
/// <param name="logger">Receives the outcome of each call</param>
public sealed class TelegramBotNotificationChannel(
    IHttpClientFactory httpClientFactory,
    IOwnerNotificationSettingsRepository settings,
    ISecretProtector secretProtector,
    ILogger<TelegramBotNotificationChannel> logger) : IOwnerNotificationChannel, IBotPairingReader
{
    private const char QueryMark = '?';
    private const char QueryJoin = '&';
    private const char QueryAssign = '=';
    private const int ReadChunkBytes = 8192;

    private static readonly JsonSerializerOptions JsonOptions = new() { MaxDepth = TelegramBotApiContract.MaxJsonDepth };
    private static readonly long LatestUnixSeconds = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    public async Task<OwnerNotificationDelivery> DeliverAsync(OwnerNotificationText text, CancellationToken cancellationToken)
    {
        var setting = await settings.GetAsync(cancellationToken);
        if (setting.ProtectedBotToken is null || setting.ChatId is null || setting.ChannelState != OwnerNotificationChannelState.Ready)
        {
            return new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Refused, null);
        }

        string botToken;
        try
        {
            botToken = secretProtector.Unprotect(setting.ProtectedBotToken);
        }
        catch (CryptographicException)
        {
            return new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.TokenRejected, null);
        }

        if (!BotTokenRule.IsValid(botToken))
        {
            return new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Refused, null);
        }

        var body = new TelegramBotSendBody(setting.ChatId.Value, text.Value, new TelegramBotLinkPreviewOptions(IsDisabled: true));
        using var request = new HttpRequestMessage(HttpMethod.Post, CallAddress(botToken, TelegramBotApiContract.SendMessage))
        {
            Content = JsonContent.Create(body),
        };
        var call = await CallAsync(request, isSend: true, TelegramBotApiContract.MaxResponseBytes, cancellationToken);
        var outcome = call.Outcome == OwnerNotificationDeliveryOutcome.Delivered && !AnswerIsOk<JsonElement>(call.Body)
            ? OwnerNotificationDeliveryOutcome.Refused
            : call.Outcome;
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

        using var request = new HttpRequestMessage(HttpMethod.Get, UpdatesAddress(botToken, offset));
        var call = await CallAsync(request, isSend: false, TelegramBotApiContract.MaxUpdatesResponseBytes, cancellationToken);
        var answer = call.Outcome == OwnerNotificationDeliveryOutcome.Delivered
            ? Read<IReadOnlyList<TelegramBotUpdate>>(call.Body)
            : null;
        var outcome = call.Outcome == OwnerNotificationDeliveryOutcome.Delivered && answer is not { Ok: true, Result: not null }
            ? OwnerNotificationDeliveryOutcome.Refused
            : call.Outcome;
        logger.LogInformation("Owner notification bot updates read ended ({Outcome}, {StatusCode})", outcome, StatusOf(call));
        if (outcome != OwnerNotificationDeliveryOutcome.Delivered)
        {
            return new BotPairingUpdatesRead(outcome, offset, null);
        }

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

    private static bool IsStartWithCode(TelegramBotMessage message, byte[] expected, long notBeforeUnix) =>
        message is { Chat: { } chat, From: { } sender, Text: { } text }
        && string.Equals(chat.Type, TelegramBotApiContract.PrivateChatType, StringComparison.Ordinal)
        && chat.Id == sender.Id
        && !sender.IsBot
        && message.Date >= notBeforeUnix
        && message.Date <= LatestUnixSeconds
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(text), expected);

    private static string CallAddress(string botToken, string method) => TelegramBotApiContract.BaseUrl + botToken + "/" + method;

    private static string UpdatesAddress(string botToken, long offset) =>
        CallAddress(botToken, TelegramBotApiContract.GetUpdates)
        + QueryMark + TelegramBotApiContract.OffsetKey + QueryAssign + offset.ToString(CultureInfo.InvariantCulture)
        + QueryJoin + TelegramBotApiContract.LimitKey + QueryAssign + TelegramBotApiContract.UpdatesLimit.ToString(CultureInfo.InvariantCulture)
        + QueryJoin + TelegramBotApiContract.TimeoutKey + QueryAssign + TelegramBotApiContract.UpdatesTimeoutSeconds.ToString(CultureInfo.InvariantCulture)
        + QueryJoin + TelegramBotApiContract.AllowedUpdatesKey + QueryAssign + Uri.EscapeDataString(TelegramBotApiContract.AllowedUpdatesValue);

    private static int? StatusOf(TelegramBotCallResult call) => call.Status is { } status ? (int)status : null;

    private async Task<TelegramBotCallResult> CallAsync(
        HttpRequestMessage request, bool isSend, long maxBodyBytes, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(TelegramBotApiContract.HttpClientName);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            using var bodyLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            bodyLimit.CancelAfter(client.Timeout);
            var outcome = TelegramBotOutcomeMapper.Map(response.StatusCode, isSend);
            if (outcome == OwnerNotificationDeliveryOutcome.Delivered)
            {
                var body = await ReadBoundedAsync(response, maxBodyBytes, bodyLimit.Token);
                return new TelegramBotCallResult(body is null ? OwnerNotificationDeliveryOutcome.Refused : outcome, response.StatusCode, body, null);
            }

            var retryAfter = response.StatusCode == HttpStatusCode.TooManyRequests
                ? RetryAfterOf(await ReadBoundedAsync(response, TelegramBotApiContract.MaxErrorBodyBytes, bodyLimit.Token))
                : null;
            return new TelegramBotCallResult(outcome, response.StatusCode, null, retryAfter);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Owner notification bot call failed ({ExceptionType})", exception.GetType().Name);
            return new TelegramBotCallResult(
                isSend ? OwnerNotificationDeliveryOutcome.Ambiguous : OwnerNotificationDeliveryOutcome.NotSent, null, null, null);
        }
        catch (TelegramBotRequestRefusedException exception)
        {
            logger.LogWarning("Owner notification bot call failed ({ExceptionType})", exception.GetType().Name);
            return new TelegramBotCallResult(OwnerNotificationDeliveryOutcome.Refused, null, null, null);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning("Owner notification bot call failed ({ExceptionType})", exception.GetType().Name);
            return new TelegramBotCallResult(OwnerNotificationDeliveryOutcome.NotSent, null, null, null);
        }
    }

    private static async Task<byte[]?> ReadBoundedAsync(HttpResponseMessage response, long maxBytes, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > maxBytes)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static int? RetryAfterOf(byte[]? body) =>
        Read<JsonElement>(body)?.Parameters?.RetryAfter is { } seconds and >= 0 ? seconds : null;

    private static bool AnswerIsOk<T>(byte[]? body) => Read<T>(body)?.Ok == true;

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
}
