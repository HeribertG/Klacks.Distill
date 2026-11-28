// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using System.Text.Json;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Stands in for Microsoft Graph: answers every request with one status, body and optional Retry-After, and records method, address
/// and Authorization header of each request.
/// </summary>
/// <param name="statusCode">Status of every answer</param>
/// <param name="body">JSON body of every answer</param>
/// <param name="retryAfter">Retry-After of every answer, or none</param>
internal sealed class FakeGraphHttpHandler(HttpStatusCode statusCode, string body, TimeSpan? retryAfter = null) : HttpMessageHandler
{
    internal List<HttpMethod> Methods { get; } = [];

    internal List<Uri> Uris { get; } = [];

    internal List<string?> Authorizations { get; } = [];

    internal static string Answer(params string[] webLinks) =>
        JsonSerializer.Serialize(new { value = webLinks.Select((link, index) => new { id = $"AAMk{index}", webLink = link }).ToList() });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Methods.Add(request.Method);
        Uris.Add(request.RequestUri!);
        Authorizations.Add(request.Headers.Authorization?.ToString());
        var response = new HttpResponseMessage(statusCode) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };
        if (retryAfter is { } delay)
        {
            response.Headers.RetryAfter = new RetryConditionHeaderValue(delay);
        }

        return Task.FromResult(response);
    }
}
