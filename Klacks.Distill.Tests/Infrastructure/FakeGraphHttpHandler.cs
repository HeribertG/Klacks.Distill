// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using System.Text.Json;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Stands in for Microsoft Graph: answers every message request with one status, body and optional Retry-After, a well-known folder
/// request with the id set in <see cref="FolderIds"/> (404 when none is set), and records method, address and Authorization header of
/// each request.
/// </summary>
/// <param name="statusCode">Status of every answer</param>
/// <param name="body">JSON body of every answer</param>
/// <param name="retryAfter">Retry-After of every answer, or none</param>
internal sealed class FakeGraphHttpHandler(HttpStatusCode statusCode, string body, TimeSpan? retryAfter = null) : HttpMessageHandler
{
    private const string MailFoldersSegment = "/mailFolders/";

    internal List<HttpMethod> Methods { get; } = [];

    internal List<Uri> Uris { get; } = [];

    internal List<string?> Authorizations { get; } = [];

    internal Dictionary<string, string> FolderIds { get; } = new(StringComparer.Ordinal);

    internal HttpStatusCode? FolderStatus { get; set; }

    internal static string Answer(params string[] webLinks) =>
        JsonSerializer.Serialize(new { value = webLinks.Select((link, index) => new { id = $"AAMk{index}", webLink = link }).ToList() });

    internal static string AnswerCopies(params (string WebLink, string FolderId)[] copies) =>
        JsonSerializer.Serialize(new
        {
            value = copies.Select((copy, index) => new { id = $"AAMk{index}", webLink = copy.WebLink, parentFolderId = copy.FolderId }).ToList(),
        });

    internal static string AnswerDatedCopies(params (string WebLink, string FolderId, string ReceivedDateTime)[] copies) =>
        JsonSerializer.Serialize(new
        {
            value = copies.Select((copy, index) => new
            {
                id = $"AAMk{index}", webLink = copy.WebLink, parentFolderId = copy.FolderId, receivedDateTime = copy.ReceivedDateTime,
            }).ToList(),
        });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Methods.Add(request.Method);
        Uris.Add(request.RequestUri!);
        Authorizations.Add(request.Headers.Authorization?.ToString());
        var path = request.RequestUri!.AbsolutePath;
        if (path.Contains(MailFoldersSegment, StringComparison.Ordinal) && FolderStatus is { } folderStatus)
        {
            var refused = new HttpResponseMessage(folderStatus);
            if (retryAfter is { } wait)
            {
                refused.Headers.RetryAfter = new RetryConditionHeaderValue(wait);
            }

            return Task.FromResult(refused);
        }

        if (path.Contains(MailFoldersSegment, StringComparison.Ordinal))
        {
            return Task.FromResult(FolderIds.TryGetValue(path[(path.LastIndexOf('/') + 1)..], out var folderId)
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonSerializer.Serialize(new { id = folderId }), Encoding.UTF8, MediaTypeNames.Application.Json),
                }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        var response = new HttpResponseMessage(statusCode) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };
        if (retryAfter is { } delay)
        {
            response.Headers.RetryAfter = new RetryConditionHeaderValue(delay);
        }

        return Task.FromResult(response);
    }
}
