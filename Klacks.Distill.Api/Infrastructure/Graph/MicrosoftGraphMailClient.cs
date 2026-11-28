// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Klacks.Distill.Api.Infrastructure.Graph;

/// <summary>
/// Hand-written read-only client for one Graph request: <c>GET https://graph.microsoft.com/v1.0/me/messages</c> with
/// <c>$select=id,webLink</c>, <c>$top=2</c> and <c>$filter=internetMessageId eq '&lt;id&gt;'</c>, the id checked by
/// <see cref="InternetMessageIdRule"/>, its single quotes doubled (OData) and the whole filter percent-encoded; the token goes only in
/// the Authorization header. Before anything is sent the built request is checked against <see cref="GraphRequestShape"/>, and any
/// other shape throws. 200 with exactly one item that has a webLink is found, none is not found, two are ambiguous; 401
/// unauthorized, 403 forbidden, 429 rate limited with its Retry-After seconds; every other status, a network failure, a timeout and
/// an unreadable answer are unavailable. No retry. Log lines carry the operation, the HTTP status, the exception type or the kind.
/// </summary>
/// <param name="httpClientFactory">Creates the named client without redirects and without its own loggers</param>
/// <param name="logger">Logs failures without token, Message-ID, address or Graph's error text</param>
/// <param name="isAllowedRequest">The shape check every built request passes before it is sent; the public constructor (the only one
/// dependency injection uses) always gives <see cref="GraphRequestShape.IsAllowed"/>, tests may give another to prove it is called</param>
public sealed class MicrosoftGraphMailClient : IMicrosoftGraphMailClient
{
    private const string NotAllowedMessage = "This Microsoft Graph request is not on the read-only allow-list.";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MicrosoftGraphMailClient> _logger;
    private readonly Func<HttpRequestMessage, bool> _isAllowedRequest;

    public MicrosoftGraphMailClient(IHttpClientFactory httpClientFactory, ILogger<MicrosoftGraphMailClient> logger)
        : this(httpClientFactory, logger, GraphRequestShape.IsAllowed)
    {
    }

    internal MicrosoftGraphMailClient(
        IHttpClientFactory httpClientFactory, ILogger<MicrosoftGraphMailClient> logger, Func<HttpRequestMessage, bool> isAllowedRequest)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _isAllowedRequest = isAllowedRequest;
    }

    public async Task<GraphWebLinkLookup> FindWebLinkAsync(string accessToken, string internetMessageId, CancellationToken cancellationToken)
    {
        if (InternetMessageIdRule.Normalize(internetMessageId) is not { } messageId)
        {
            return GraphWebLinkLookup.Of(GraphWebLinkLookupKind.NotFound);
        }

        using var client = _httpClientFactory.CreateClient(GraphApiConstants.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, LookupUri(messageId));
        if (!_isAllowedRequest(request))
        {
            throw new InvalidOperationException(NotAllowedMessage);
        }

        request.Headers.Authorization =new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, accessToken);
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            return await ReadAsync(response, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("Microsoft Graph request {Operation} failed: {ErrorType}", GraphApiConstants.LookupOperation, exception.GetType().Name);
            return GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unavailable);
        }
    }

    private static Uri LookupUri(string messageId)
    {
        var filter = string.Format(
            CultureInfo.InvariantCulture,
            GraphApiConstants.FilterFormat,
            messageId.Replace(GraphApiConstants.SingleQuote, GraphApiConstants.DoubledQuote, StringComparison.Ordinal));
        var query = string.Format(
            CultureInfo.InvariantCulture, GraphApiConstants.QueryFormat, GraphApiConstants.SelectedFields, GraphApiConstants.MaxMatches,
            Uri.EscapeDataString(filter));
        return new Uri(new Uri(GraphApiConstants.BaseAddress), GraphApiConstants.MessagesPath + query);
    }

    private static int? RetryAfterSeconds(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta is { } delay ? (int)Math.Ceiling(delay.TotalSeconds) : null;

    private async Task<GraphWebLinkLookup> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        switch (response.StatusCode)
        {
            case HttpStatusCode.OK:
                break;
            case HttpStatusCode.Unauthorized:
                return Logged(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unauthorized), response.StatusCode);
            case HttpStatusCode.Forbidden:
                return Logged(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Forbidden), response.StatusCode);
            case HttpStatusCode.TooManyRequests:
                return Logged(GraphWebLinkLookup.Limited(RetryAfterSeconds(response)), response.StatusCode);
            default:
                return Logged(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unavailable), response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var body = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = body.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty(GraphApiConstants.ValueProperty, out var items)
            || items.ValueKind != JsonValueKind.Array)
        {
            return Logged(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unavailable), response.StatusCode);
        }

        switch (items.GetArrayLength())
        {
            case 0:
                return GraphWebLinkLookup.Of(GraphWebLinkLookupKind.NotFound);
            case 1:
                var item = items[0];
                return item.ValueKind == JsonValueKind.Object
                    && item.TryGetProperty(GraphApiConstants.WebLinkProperty, out var link)
                    && link.ValueKind == JsonValueKind.String
                    && !string.IsNullOrEmpty(link.GetString())
                        ? GraphWebLinkLookup.Found(link.GetString()!)
                        : Logged(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unavailable), response.StatusCode);
            default:
                return GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Ambiguous);
        }
    }

    private GraphWebLinkLookup Logged(GraphWebLinkLookup lookup, HttpStatusCode status)
    {
        _logger.LogWarning(
            "Microsoft Graph request {Operation} answered {StatusCode}: {Kind}", GraphApiConstants.LookupOperation, (int)status, lookup.Kind);
        return lookup;
    }
}
