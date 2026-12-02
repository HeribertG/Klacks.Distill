// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// The only way Distill takes part in the Discourse device authorisation: the four requests of <see cref="DiscourseAuthorisationRoutes"/>
/// on the forum host the owner typed, never with a key, a client id header or a cookie. The host is checked first on every call (exactly
/// its normalised public form) and nothing is sent otherwise; the named client's guard (<see cref="DiscourseAuthorisationGuardHandler"/>)
/// checks every request again. The probe (<see cref="ProbeAsync"/>) asks <c>site/basic-info.json</c> (a JSON object with a string
/// title and a boolean <c>login_required</c>, else not Discourse; a 404 is not Discourse; a rate limit is a rate limit; any other
/// failure, a redirect or a non-JSON answer is unavailable) and then reads only the headers of <c>HEAD user-api-key/new</c>: version
/// <see cref="DiscourseDefaults.MinAuthApiVersion"/> or newer and the device-code flag, else no device code (also for a 404); a redirect
/// or a server error is unavailable. The device request sends exactly six fields (application name, client id, the scope
/// <see cref="DiscourseDefaults.RequestedScope"/>, the public key, the nonce and the padding <see cref="DiscourseDefaults.Padding"/>);
/// its answer is used only when the device code and the user code have their shapes and the lifetime is positive (it is capped at
/// <see cref="DiscourseDefaults.MaxAuthorisationSeconds"/>, the interval kept between <see cref="DiscourseDefaults.MinPollIntervalSeconds"/>
/// and <see cref="DiscourseAuthorisationConstants.MaxPollIntervalSeconds"/>); the request token of the activation link is taken only
/// from a link that is exactly the activation path on the stored host, and a token of the wrong shape there fails the request. A 403 on
/// the device request means the forum does not allow the read scope. The poll sends only the device code and accepts only the four
/// known states, <c>authorized</c> only with a payload. No URL from an answer is ever requested. A failure is a result, never an
/// exception; only a cancellation by the caller propagates. Log lines carry the route label, the kind and an exception type only.
/// </summary>
/// <param name="httpClientFactory">Creates the named client without redirects, with a timeout, the guard and the private-address check</param>
/// <param name="options">The limits and headers of the authorisation client, registered under its client name</param>
/// <param name="logger">Logs failures without content</param>
public sealed class DiscourseAuthorisationClient(
    IHttpClientFactory httpClientFactory,
    [FromKeyedServices(DiscourseAuthorisationConstants.HttpClientName)] NetworkClientOptions options,
    ILogger<DiscourseAuthorisationClient> logger)
{
    private const char PathSeparator = '/';
    private const char QueryJoin = '&';

    private static readonly JsonSerializerOptions BodyOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <summary>
    /// Probes whether the host is a Discourse forum with the device flow.
    /// </summary>
    /// <param name="host">The normalised forum host</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<DiscourseProbe> ProbeAsync(string host, CancellationToken cancellationToken)
    {
        if (!MastodonApiPaths.IsNormalisedHost(host))
        {
            NotSent(DiscourseAuthorisationConstants.InfoRoute);
            return new DiscourseProbe(DiscourseProbeKind.Unavailable);
        }

        using var info = await SendJsonAsync(
            DiscourseAuthorisationConstants.InfoRoute, HttpMethod.Get, host, DiscourseAuthorisationRoutes.BasicInfo, null, true, cancellationToken);
        switch (info.Kind)
        {
            case NetworkCallKind.Ok:
                break;
            case NetworkCallKind.Gone:
                return new DiscourseProbe(DiscourseProbeKind.NotDiscourse);
            case NetworkCallKind.RateLimited:
                return new DiscourseProbe(DiscourseProbeKind.RateLimited, RetryAfterSeconds: info.RetryAfterSeconds);
            default:
                return new DiscourseProbe(DiscourseProbeKind.Unavailable);
        }

        var root = info.Body!.RootElement;
        var loginRequired = MastodonJsonReader.Child(root, DiscourseAuthorisationConstants.LoginRequiredProperty).ValueKind;
        if (MastodonJsonReader.ReadString(root, DiscourseAuthorisationConstants.TitleProperty) is not { } title
            || loginRequired is not (JsonValueKind.True or JsonValueKind.False))
        {
            return new DiscourseProbe(DiscourseProbeKind.NotDiscourse);
        }

        var head = await HeadProbeAsync(host, cancellationToken);
        return head.Kind == DiscourseProbeKind.Ok
            ? new DiscourseProbe(DiscourseProbeKind.Ok, TextSanitizer.CleanName(title, DiscourseAuthorisationConstants.MaxForumTitleChars))
            : head;
    }

    /// <summary>
    /// Requests a device code for a user API key with the read scope.
    /// </summary>
    /// <param name="host">The normalised forum host</param>
    /// <param name="clientId">The client id (32 lower-case hex)</param>
    /// <param name="publicKeyPem">The attempt's RSA public key as SPKI PEM</param>
    /// <param name="nonce">The attempt's nonce</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<NetworkCallResult<DiscourseDeviceRequest>> RequestDeviceCodeAsync(
        string host, string clientId, string publicKeyPem, string nonce, CancellationToken cancellationToken)
    {
        if (!MastodonApiPaths.IsNormalisedHost(host) || !DiscourseUserApiKeyRules.IsClientId(clientId))
        {
            NotSent(DiscourseAuthorisationConstants.DeviceRoute);
            return NetworkCallResult<DiscourseDeviceRequest>.Fail(NetworkCallKind.Failed);
        }

        var body = new DeviceBody(
            DiscourseDefaults.ApplicationName, clientId, DiscourseDefaults.RequestedScope, publicKeyPem, nonce, DiscourseDefaults.Padding);
        using var reply = await SendJsonAsync(
            DiscourseAuthorisationConstants.DeviceRoute, HttpMethod.Post, host, DiscourseAuthorisationRoutes.Device, body, false, cancellationToken);
        if (reply.Body is null)
        {
            return NetworkCallResult<DiscourseDeviceRequest>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        return DeviceRequestOf(reply.Body.RootElement, host) is { } request
            ? NetworkCallResult<DiscourseDeviceRequest>.Ok(request)
            : Unreadable<DiscourseDeviceRequest>(DiscourseAuthorisationConstants.DeviceRoute);
    }

    /// <summary>
    /// Polls the forum once for the device code.
    /// </summary>
    /// <param name="host">The normalised forum host</param>
    /// <param name="deviceCode">The device code (64 lower-case hex)</param>
    /// <param name="cancellationToken">Cancels the call</param>
    internal async Task<NetworkCallResult<DiscoursePollAnswer>> PollAsync(string host, string deviceCode, CancellationToken cancellationToken)
    {
        if (!MastodonApiPaths.IsNormalisedHost(host) || !DiscourseUserApiKeyRules.IsDeviceCode(deviceCode))
        {
            NotSent(DiscourseAuthorisationConstants.PollRoute);
            return NetworkCallResult<DiscoursePollAnswer>.Fail(NetworkCallKind.Failed);
        }

        using var reply = await SendJsonAsync(
            DiscourseAuthorisationConstants.PollRoute, HttpMethod.Post, host, DiscourseAuthorisationRoutes.Poll, new PollBody(deviceCode), false,
            cancellationToken);
        if (reply.Body is null)
        {
            return NetworkCallResult<DiscoursePollAnswer>.Fail(reply.Kind, reply.RetryAfterSeconds);
        }

        var root = reply.Body.RootElement;
        var status = MastodonJsonReader.ReadString(root, DiscourseAuthorisationConstants.StatusProperty);
        var payload = MastodonJsonReader.ReadString(root, DiscourseAuthorisationConstants.PayloadProperty);
        if (status is null
            || !DiscourseAuthorisationConstants.PollStatuses.Contains(status)
            || (status == DiscourseAuthorisationConstants.AuthorizedStatus && string.IsNullOrWhiteSpace(payload)))
        {
            return Unreadable<DiscoursePollAnswer>(DiscourseAuthorisationConstants.PollRoute);
        }

        return NetworkCallResult<DiscoursePollAnswer>.Ok(
            new DiscoursePollAnswer(status, status == DiscourseAuthorisationConstants.AuthorizedStatus ? payload : null));
    }

    private static DiscourseDeviceRequest? DeviceRequestOf(JsonElement root, string host)
    {
        var deviceCode = MastodonJsonReader.ReadString(root, DiscourseAuthorisationConstants.DeviceCodeProperty);
        var userCode = MastodonJsonReader.ReadString(root, DiscourseAuthorisationConstants.UserCodeProperty);
        var expires = MastodonJsonReader.Child(root, DiscourseAuthorisationConstants.ExpiresInProperty);
        var interval = MastodonJsonReader.Child(root, DiscourseAuthorisationConstants.IntervalProperty);
        if (!DiscourseUserApiKeyRules.IsDeviceCode(deviceCode)
            || !DiscourseUserApiKeyRules.IsUserCode(userCode)
            || expires.ValueKind != JsonValueKind.Number || !expires.TryGetInt32(out var expiresIn) || expiresIn <= 0
            || !TryReadInterval(interval, out var intervalSeconds)
            || !TryReadRequestToken(MastodonJsonReader.ReadString(root, DiscourseAuthorisationConstants.VerificationWithRequestProperty), host, out var token))
        {
            return null;
        }

        return new DiscourseDeviceRequest(
            deviceCode,
            userCode,
            token,
            Math.Min(expiresIn, DiscourseDefaults.MaxAuthorisationSeconds),
            Math.Clamp(intervalSeconds, DiscourseDefaults.MinPollIntervalSeconds, DiscourseAuthorisationConstants.MaxPollIntervalSeconds));
    }

    private static bool TryReadInterval(JsonElement interval, out int seconds)
    {
        seconds = DiscourseDefaults.MinPollIntervalSeconds;
        if (interval.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return true;
        }

        return interval.ValueKind == JsonValueKind.Number && interval.TryGetInt32(out seconds) && seconds >= 0;
    }

    private static bool TryReadRequestToken(string? link, string host, out string? token)
    {
        token = null;
        if (link is null
            || !Uri.TryCreate(link, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !string.Equals(uri.IdnHost, host, StringComparison.Ordinal)
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0
            || uri.Fragment.Length > 0
            || !string.Equals(uri.AbsolutePath, DiscourseAuthorisationConstants.ActivatePath, StringComparison.Ordinal)
            || !uri.Query.StartsWith(DiscourseAuthorisationConstants.RequestQueryPrefix, StringComparison.Ordinal))
        {
            return true;
        }

        var candidate = uri.Query[DiscourseAuthorisationConstants.RequestQueryPrefix.Length..];
        if (candidate.Contains(QueryJoin))
        {
            return true;
        }

        token = candidate;
        return DiscourseUserApiKeyRules.IsRequestToken(candidate);
    }

    private async Task<DiscourseProbe> HeadProbeAsync(string host, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(DiscourseAuthorisationConstants.HttpClientName);
        using var request = BuildRequest(HttpMethod.Head, host, DiscourseAuthorisationRoutes.Probe, null);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            var kind = response.StatusCode switch
            {
                HttpStatusCode.OK => SupportsDeviceCode(response) ? DiscourseProbeKind.Ok : DiscourseProbeKind.NoDeviceCode,
                HttpStatusCode.NotFound => DiscourseProbeKind.NoDeviceCode,
                HttpStatusCode.TooManyRequests => DiscourseProbeKind.RateLimited,
                _ => DiscourseProbeKind.Unavailable,
            };
            if (kind != DiscourseProbeKind.Ok)
            {
                logger.LogWarning("Discourse authorisation call {Route} ended: {Kind}", DiscourseAuthorisationConstants.ProbeRoute, kind);
            }

            return new DiscourseProbe(kind, RetryAfterSeconds: kind == DiscourseProbeKind.RateLimited ? BoundedJsonResponse.RetryAfterOf(response) : null);
        }
        catch (Exception exception) when (!(exception is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(
                "Discourse authorisation call {Route} ended: {Kind} ({ExceptionType})",
                DiscourseAuthorisationConstants.ProbeRoute, DiscourseProbeKind.Unavailable, exception.GetType().Name);
            return new DiscourseProbe(DiscourseProbeKind.Unavailable);
        }
    }

    private static bool SupportsDeviceCode(HttpResponseMessage response) =>
        response.Headers.TryGetValues(DiscourseAuthorisationConstants.ApiVersionHeader, out var versions)
        && int.TryParse(versions.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
        && version >= DiscourseDefaults.MinAuthApiVersion
        && response.Headers.TryGetValues(DiscourseAuthorisationConstants.DeviceCodeHeader, out var flags)
        && string.Equals(flags.FirstOrDefault(), DiscourseAuthorisationConstants.DeviceCodeHeaderValue, StringComparison.Ordinal);

    private async Task<NetworkReply> SendJsonAsync(
        string route, HttpMethod method, string host, string path, object? body, bool notFoundIsGone, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(DiscourseAuthorisationConstants.HttpClientName);
        using var request = BuildRequest(method, host, path, body);
        var reply = await BoundedJsonResponse.SendAsync(client, request, notFoundIsGone, options, cancellationToken);
        if (reply.Kind != NetworkCallKind.Ok)
        {
            if (reply.ExceptionType is { } exceptionType)
            {
                logger.LogWarning("Discourse authorisation call {Route} ended: {Kind} ({ExceptionType})", route, reply.Kind, exceptionType);
            }
            else
            {
                logger.LogWarning("Discourse authorisation call {Route} ended: {Kind}", route, reply.Kind);
            }
        }

        return reply;
    }

    private static HttpRequestMessage BuildRequest(HttpMethod method, string host, string path, object? body) =>
        new(method, new UriBuilder(Uri.UriSchemeHttps, host) { Path = PathSeparator + path }.Uri)
        {
            Content = body is null
                ? null
                : new StringContent(JsonSerializer.Serialize(body, body.GetType(), BodyOptions), Encoding.UTF8, MediaTypeNames.Application.Json),
        };

    private void NotSent(string route) =>
        logger.LogWarning("Discourse authorisation call {Route} was not sent: {Result}", route, DiscourseAuthorisationConstants.InvalidInputLabel);

    private NetworkCallResult<T> Unreadable<T>(string route)
    {
        logger.LogWarning("Discourse authorisation call {Route} ended: {Kind}", route, NetworkCallKind.Failed);
        return NetworkCallResult<T>.Fail(NetworkCallKind.Failed);
    }

    private sealed record DeviceBody(string ApplicationName, string ClientId, string Scopes, string PublicKey, string Nonce, string Padding)
    {
        private bool PrintMembers(StringBuilder builder) => false;
    }

    private sealed record PollBody(string DeviceCode)
    {
        private bool PrintMembers(StringBuilder builder) => false;
    }
}
