// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Writes the events of an assistant turn to the response as server-sent events: on begin the status, the event-stream content type and
/// the hint against proxy buffering (the cache header is the middleware's no-store; no connection header is set, because it is invalid
/// in HTTP/2), then each event as "event: name" and one "data:" line of JSON (a line break inside a text is escaped by the JSON, so
/// an event can never be split or forged), flushed at once.
/// @param response - The response of the request
/// </summary>

using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Http.Features;

namespace Klacks.Distill.Api.Presentation.Hosting;

public sealed class SseWriter(HttpResponse response) : IAssistantEventSink
{
    private static readonly JsonSerializerOptions DataJson = new(JsonSerializerDefaults.Web);

    public async Task BeginAsync(CancellationToken cancellationToken)
    {
        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = MediaTypeNames.Text.EventStream;
        response.Headers[AssistantRequestLimits.ProxyBufferingHeaderName] = AssistantRequestLimits.ProxyBufferingOff;
        response.HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        await response.StartAsync(cancellationToken);
    }

    public async Task WriteAsync(AssistantStreamEvent streamEvent, CancellationToken cancellationToken)
    {
        var text = new StringBuilder()
            .Append(AssistantRequestLimits.EventPrefix).Append(streamEvent.Name).Append(AssistantRequestLimits.LineEnd)
            .Append(AssistantRequestLimits.DataPrefix).Append(JsonSerializer.Serialize(streamEvent.Data, DataJson)).Append(AssistantRequestLimits.LineEnd)
            .Append(AssistantRequestLimits.LineEnd)
            .ToString();
        await response.WriteAsync(text, Encoding.UTF8, cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }
}
