// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Hand-written client for the two endpoints of Microsoft's identity platform that Distill needs (device code and token), without
/// MSAL and without a token cache. The address is always https://login.microsoftonline.com/{tenant}/..., the tenant comes only from
/// the settings, and redirects are not followed. Only 200, 400 and 401 answers are read (OAuth errors come as 400, an error of the
/// application itself may come as 401); every other status, a network failure, a timeout or an unreadable answer is a failure (a poll
/// reports it as unavailable, not as final). <c>invalid_client</c> and <c>unauthorized_client</c> (400 or 401) mean Microsoft rejected
/// the configured application: start and poll report it as client rejected (final), a refresh as client rejected too, which does not
/// ask for a new sign-in. Any other 401 is no usable answer. The scope is one of two fixed constants (the Outlook IMAP scope or the Graph
/// <c>Mail.ReadBasic</c> scope), never free text. For the Graph refresh only, <c>consent_required</c> also counts as rejected (the
/// optional consent is missing or withdrawn); the mailbox refresh keeps its mapping. Log lines carry the operation, the HTTP status,
/// the exception type or the result kind;
/// never a body, a code, a token or Microsoft's error text.
/// </summary>
/// <param name="httpClientFactory">Creates the named client without redirects and with a timeout</param>
/// <param name="options">Client id and tenant</param>
/// <param name="logger">Logs failures without any code or token</param>
public sealed class MicrosoftTokenClient(
    IHttpClientFactory httpClientFactory,
    IOptions<MicrosoftSignInOptions> options,
    ILogger<MicrosoftTokenClient> logger) : IMicrosoftTokenClient
{
    public Task<MicrosoftDeviceCodeStart> StartDeviceCodeAsync(CancellationToken cancellationToken) =>
        StartAsync(MicrosoftIdentityConstants.Scopes, MicrosoftIdentityConstants.StartOperation, cancellationToken);

    public Task<MicrosoftDeviceCodeStart> StartOpenLinkDeviceCodeAsync(CancellationToken cancellationToken) =>
        StartAsync(MicrosoftIdentityConstants.GraphScopes, MicrosoftIdentityConstants.OpenLinkStartOperation, cancellationToken);

    public Task<MicrosoftTokenRefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
        RefreshWithAsync(
            refreshToken, MicrosoftIdentityConstants.Scopes, MicrosoftIdentityConstants.RefreshOperation, consentMissingIsRejection: false,
            cancellationToken);

    public Task<MicrosoftTokenRefreshResult> RefreshForGraphAsync(string refreshToken, CancellationToken cancellationToken) =>
        RefreshWithAsync(
            refreshToken, MicrosoftIdentityConstants.GraphScopes, MicrosoftIdentityConstants.GraphRefreshOperation,
            consentMissingIsRejection: true, cancellationToken);

    private async Task<MicrosoftDeviceCodeStart> StartAsync(string scopes, string operation, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return MicrosoftDeviceCodeStart.Of(MicrosoftDeviceCodeStartKind.Unavailable);
        }

        using var reply = await PostAsync(
            MicrosoftIdentityConstants.DeviceCodePathFormat,
            new Dictionary<string, string>
            {
                [MicrosoftIdentityConstants.ClientIdField] = settings.ClientId,
                [MicrosoftIdentityConstants.ScopeField] = scopes,
            },
            operation,
            cancellationToken);
        if (reply is null)
        {
            return MicrosoftDeviceCodeStart.Of(MicrosoftDeviceCodeStartKind.Unavailable);
        }

        if (reply.StatusCode != HttpStatusCode.OK)
        {
            var kind = IsClientRejected(reply) ? MicrosoftDeviceCodeStartKind.ClientRejected : MicrosoftDeviceCodeStartKind.Unavailable;
            logger.LogWarning(
                "Microsoft sign-in request {Operation} was refused with status {StatusCode}: {Kind}", operation, (int)reply.StatusCode, kind);
            return MicrosoftDeviceCodeStart.Of(kind);
        }

        var root = reply.Body.RootElement;
        var deviceCode = ReadString(root, MicrosoftIdentityConstants.DeviceCodeProperty);
        var userCode = ReadString(root, MicrosoftIdentityConstants.UserCodeProperty);
        var verificationUri = ReadString(root, MicrosoftIdentityConstants.VerificationUriProperty);
        var expiresIn = ReadSeconds(root, MicrosoftIdentityConstants.ExpiresInProperty);
        var interval = Math.Max(
            ReadSeconds(root, MicrosoftIdentityConstants.IntervalProperty) ?? MicrosoftIdentityConstants.DefaultIntervalSeconds,
            MicrosoftIdentityConstants.DefaultIntervalSeconds);
        if (string.IsNullOrEmpty(deviceCode) || string.IsNullOrEmpty(userCode) || expiresIn is not > 0 || !IsHttps(verificationUri))
        {
            logger.LogWarning("Microsoft sign-in request {Operation} gave an unusable answer", operation);
            return MicrosoftDeviceCodeStart.Of(MicrosoftDeviceCodeStartKind.Unavailable);
        }

        return MicrosoftDeviceCodeStart.Started(new MicrosoftDeviceCode(deviceCode, userCode, verificationUri, expiresIn.Value, interval));
    }

    public async Task<MicrosoftTokenPollResult> PollDeviceCodeAsync(string deviceCode, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Failed);
        }

        using var reply = await PostAsync(
            MicrosoftIdentityConstants.TokenPathFormat,
            new Dictionary<string, string>
            {
                [MicrosoftIdentityConstants.GrantTypeField] = MicrosoftIdentityConstants.DeviceCodeGrantType,
                [MicrosoftIdentityConstants.ClientIdField] = settings.ClientId,
                [MicrosoftIdentityConstants.DeviceCodeField] = deviceCode,
            },
            MicrosoftIdentityConstants.PollOperation,
            cancellationToken);
        var result = reply is null ? MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Unavailable) : ToPollResult(reply);
        if (result.Kind is not (MicrosoftTokenPollKind.Succeeded or MicrosoftTokenPollKind.Pending or MicrosoftTokenPollKind.SlowDown))
        {
            logger.LogWarning(
                "Microsoft sign-in request {Operation} ended: {Kind}", MicrosoftIdentityConstants.PollOperation, result.Kind);
        }

        return result;
    }

    private async Task<MicrosoftTokenRefreshResult> RefreshWithAsync(
        string refreshToken, string scopes, string operation, bool consentMissingIsRejection, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed);
        }

        using var reply = await PostAsync(
            MicrosoftIdentityConstants.TokenPathFormat,
            new Dictionary<string, string>
            {
                [MicrosoftIdentityConstants.GrantTypeField] = MicrosoftIdentityConstants.RefreshTokenGrantType,
                [MicrosoftIdentityConstants.ClientIdField] = settings.ClientId,
                [MicrosoftIdentityConstants.RefreshTokenField] = refreshToken,
                [MicrosoftIdentityConstants.ScopeField] = scopes,
            },
            operation,
            cancellationToken);
        var result = reply is null
            ? MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed)
            : ToRefreshResult(reply, consentMissingIsRejection);
        if (result.Kind != MicrosoftTokenRefreshKind.Refreshed)
        {
            logger.LogWarning("Microsoft sign-in request {Operation} ended: {Kind}", operation, result.Kind);
        }

        return result;
    }

    private static MicrosoftTokenPollResult ToPollResult(Reply reply)
    {
        if (reply.StatusCode == HttpStatusCode.OK)
        {
            var tokens = ReadTokens(reply.Body.RootElement);
            return tokens is null ? MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Failed) : MicrosoftTokenPollResult.Succeeded(tokens);
        }

        if (IsClientRejected(reply))
        {
            return MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.ClientRejected);
        }

        if (reply.StatusCode == HttpStatusCode.Unauthorized)
        {
            return MicrosoftTokenPollResult.Of(MicrosoftTokenPollKind.Unavailable);
        }

        return MicrosoftTokenPollResult.Of(ReadString(reply.Body.RootElement, MicrosoftIdentityConstants.ErrorProperty) switch
        {
            MicrosoftIdentityConstants.AuthorizationPendingError => MicrosoftTokenPollKind.Pending,
            MicrosoftIdentityConstants.SlowDownError => MicrosoftTokenPollKind.SlowDown,
            MicrosoftIdentityConstants.AuthorizationDeclinedError => MicrosoftTokenPollKind.Declined,
            MicrosoftIdentityConstants.ExpiredTokenError => MicrosoftTokenPollKind.Expired,
            _ => MicrosoftTokenPollKind.Failed,
        });
    }

    private static MicrosoftTokenRefreshResult ToRefreshResult(Reply reply, bool consentMissingIsRejection)
    {
        if (reply.StatusCode == HttpStatusCode.OK)
        {
            var tokens = ReadTokens(reply.Body.RootElement);
            return tokens is null
                ? MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed)
                : MicrosoftTokenRefreshResult.Refreshed(tokens);
        }

        if (IsClientRejected(reply))
        {
            return MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.ClientRejected);
        }

        if (reply.StatusCode == HttpStatusCode.Unauthorized)
        {
            return MicrosoftTokenRefreshResult.Of(MicrosoftTokenRefreshKind.Failed);
        }

        return MicrosoftTokenRefreshResult.Of(ReadString(reply.Body.RootElement, MicrosoftIdentityConstants.ErrorProperty) switch
        {
            MicrosoftIdentityConstants.InvalidGrantError or MicrosoftIdentityConstants.InteractionRequiredError => MicrosoftTokenRefreshKind.Rejected,
            MicrosoftIdentityConstants.ConsentRequiredError when consentMissingIsRejection => MicrosoftTokenRefreshKind.Rejected,
            _ => MicrosoftTokenRefreshKind.Failed,
        });
    }

    private async Task<Reply?> PostAsync(
        string pathFormat, Dictionary<string, string> fields, string operation, CancellationToken cancellationToken)
    {
        var endpoint = new UriBuilder(Uri.UriSchemeHttps, MicrosoftIdentityConstants.AuthorityHost)
        {
            Path = string.Format(CultureInfo.InvariantCulture, pathFormat, options.Value.Tenant),
        }.Uri;

        using var client = httpClientFactory.CreateClient(MicrosoftIdentityConstants.HttpClientName);
        using var content = new FormUrlEncodedContent(fields);
        try
        {
            using var response = await client.PostAsync(endpoint, content, cancellationToken);
            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized))
            {
                logger.LogWarning(
                    "Microsoft sign-in request {Operation} was answered with status {StatusCode}", operation, (int)response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var body = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return new Reply(response.StatusCode, body);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("Microsoft sign-in request {Operation} failed: {ErrorType}", operation, exception.GetType().Name);
            return null;
        }
    }

    private static bool IsClientRejected(Reply reply) =>
        reply.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized
        && ReadString(reply.Body.RootElement, MicrosoftIdentityConstants.ErrorProperty)
            is MicrosoftIdentityConstants.InvalidClientError or MicrosoftIdentityConstants.UnauthorizedClientError;

    private static MicrosoftTokens? ReadTokens(JsonElement root)
    {
        var accessToken = ReadString(root, MicrosoftIdentityConstants.AccessTokenProperty);
        return string.IsNullOrEmpty(accessToken)
            ? null
            : new MicrosoftTokens(
                accessToken,
                ReadString(root, MicrosoftIdentityConstants.RefreshTokenProperty),
                ReadSeconds(root, MicrosoftIdentityConstants.ExpiresInProperty));
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? ReadSeconds(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        return value.ValueKind == JsonValueKind.String
            && int.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null;
    }

    private static bool IsHttps([NotNullWhen(true)] string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    private sealed class Reply(HttpStatusCode statusCode, JsonDocument body) : IDisposable
    {
        internal HttpStatusCode StatusCode { get; } = statusCode;

        internal JsonDocument Body { get; } = body;

        public void Dispose() => Body.Dispose();
    }
}
