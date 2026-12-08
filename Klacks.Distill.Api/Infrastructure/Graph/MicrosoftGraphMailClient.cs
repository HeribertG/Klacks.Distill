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
/// Hand-written read-only client for the Graph message lookup: <c>GET https://graph.microsoft.com/v1.0/me/messages</c> with
/// <c>$select=id,webLink,parentFolderId,receivedDateTime</c>, <c>$top=10</c> and <c>$filter=internetMessageId eq '&lt;id&gt;'</c>, the id checked by
/// <see cref="InternetMessageIdRule"/>, its single quotes doubled (OData) and the whole filter percent-encoded; the token goes only in
/// the Authorization header. Before anything is sent every built request is checked against <see cref="GraphRequestShape"/>, and any
/// other shape throws. 200 with no item is not found; the items without a webLink are left aside, and none left is unavailable, one
/// is found. Several copies (owner decision of 2026-12-08) are resolved with as few further requests as possible: first the id of the
/// well-known folder Inbox (<c>GET me/mailFolders/inbox?$select=id</c>), and the oldest copy there is found; only without one the id
/// of Deleted Items, and the oldest copy outside it is found (<see cref="GraphMailCopyChoice"/>). A folder id that cannot be read leaves
/// that step out, and with nothing chosen the answer stays ambiguous; a folder request answered 401, 403 or 429 ends the lookup with that
/// kind like the message request. 401 unauthorized, 403 forbidden, 429 rate limited with its
/// Retry-After seconds; every other status, a network failure, a timeout and an unreadable answer are unavailable. No retry. Log
/// lines carry the operation, the HTTP status, the exception type or the kind.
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
        using var request = Request(LookupUri(messageId), accessToken);
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            return await ReadAsync(client, accessToken, response, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("Microsoft Graph request {Operation} failed: {ErrorType}", GraphApiConstants.LookupOperation, exception.GetType().Name);
            return GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unavailable);
        }
    }

    private HttpRequestMessage Request(Uri uri, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (!_isAllowedRequest(request))
        {
            request.Dispose();
            throw new InvalidOperationException(NotAllowedMessage);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, accessToken);
        return request;
    }

    private static Uri FolderUri(string wellKnownFolder) =>
        new(
            new Uri(GraphApiConstants.BaseAddress),
            GraphApiConstants.MailFoldersPath + wellKnownFolder
                + string.Format(CultureInfo.InvariantCulture, GraphApiConstants.FolderQueryFormat, GraphApiConstants.FolderSelectedFields));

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

    private async Task<GraphWebLinkLookup> ReadAsync(
        HttpClient client, string accessToken, HttpResponseMessage response, CancellationToken cancellationToken)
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

        if (items.GetArrayLength() == 0)
        {
            return GraphWebLinkLookup.Of(GraphWebLinkLookupKind.NotFound);
        }

        var copies = items.EnumerateArray().Select(CopyOf).OfType<GraphMailCopy>().ToList();
        switch (copies.Count)
        {
            case 0:
                return Logged(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unavailable), response.StatusCode);
            case 1:
                return GraphWebLinkLookup.Found(copies[0].WebLink);
        }

        var inbox = await FolderIdAsync(client, accessToken, GraphApiConstants.InboxFolder, cancellationToken);
        if (inbox.Stop is { } inboxStop)
        {
            return inboxStop;
        }

        var chosen = GraphMailCopyChoice.InInbox(copies, inbox.Id);
        if (chosen is null)
        {
            var deletedItems = await FolderIdAsync(client, accessToken, GraphApiConstants.DeletedItemsFolder, cancellationToken);
            if (deletedItems.Stop is { } deletedItemsStop)
            {
                return deletedItemsStop;
            }

            chosen = GraphMailCopyChoice.OutsideDeletedItems(copies, deletedItems.Id);
        }

        return chosen is null ? GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Ambiguous) : GraphWebLinkLookup.Found(chosen.WebLink);
    }

    private static GraphMailCopy? CopyOf(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty(GraphApiConstants.WebLinkProperty, out var link)
            || link.ValueKind != JsonValueKind.String
            || string.IsNullOrEmpty(link.GetString()))
        {
            return null;
        }

        var folderId = item.TryGetProperty(GraphApiConstants.ParentFolderIdProperty, out var folder) && folder.ValueKind == JsonValueKind.String
            ? folder.GetString()
            : null;
        var received = item.TryGetProperty(GraphApiConstants.ReceivedDateTimeProperty, out var time) && time.ValueKind == JsonValueKind.String
            && time.TryGetDateTimeOffset(out var receivedUtc)
                ? receivedUtc
                : (DateTimeOffset?)null;
        return new GraphMailCopy(link.GetString()!, folderId, received);
    }

    private async Task<(string? Id, GraphWebLinkLookup? Stop)> FolderIdAsync(
        HttpClient client, string accessToken, string wellKnownFolder, CancellationToken cancellationToken)
    {
        using var request = Request(FolderUri(wellKnownFolder), accessToken);
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                _logger.LogWarning(
                    "Microsoft Graph request {Operation} answered {StatusCode}", GraphApiConstants.FolderOperation, (int)response.StatusCode);
                return (null, response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unauthorized),
                    HttpStatusCode.Forbidden => GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Forbidden),
                    HttpStatusCode.TooManyRequests => GraphWebLinkLookup.Limited(RetryAfterSeconds(response)),
                    _ => null,
                });
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var body = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var id = body.RootElement.ValueKind == JsonValueKind.Object
                && body.RootElement.TryGetProperty(GraphApiConstants.IdProperty, out var idElement)
                && idElement.ValueKind == JsonValueKind.String
                && !string.IsNullOrEmpty(idElement.GetString())
                    ? idElement.GetString()
                    : null;
            return (id, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("Microsoft Graph request {Operation} failed: {ErrorType}", GraphApiConstants.FolderOperation, exception.GetType().Name);
            return (null, null);
        }
    }

    private GraphWebLinkLookup Logged(GraphWebLinkLookup lookup, HttpStatusCode status)
    {
        _logger.LogWarning(
            "Microsoft Graph request {Operation} answered {StatusCode}: {Kind}", GraphApiConstants.LookupOperation, (int)status, lookup.Kind);
        return lookup;
    }
}
