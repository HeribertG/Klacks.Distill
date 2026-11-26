// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Answers every request with the same status and body and records method, address and body text of each request.
/// </summary>
/// <param name="statusCode">Status of every answer</param>
/// <param name="responseBody">JSON body of every answer</param>
internal sealed class RecordingHttpMessageHandler(HttpStatusCode statusCode, string responseBody) : HttpMessageHandler
{
    internal List<HttpMethod> Methods { get; } = [];

    internal List<Uri> Uris { get; } = [];

    internal List<string> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Methods.Add(request.Method);
        Uris.Add(request.RequestUri!);
        Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(responseBody, Encoding.UTF8, MediaTypeNames.Application.Json),
        };
    }
}
