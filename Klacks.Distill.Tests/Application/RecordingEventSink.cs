// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// An event sink that keeps every event and says whether the turn began; OnWrite sees each event, after which a cancelled caller's
/// token throws, as the stream of a client that went away does.
/// </summary>
internal sealed class RecordingEventSink : IAssistantEventSink
{
    internal bool Began { get; private set; }

    internal Action<AssistantStreamEvent>? OnWrite { get; set; }

    internal List<AssistantStreamEvent> Events { get; } = [];

    internal string Text => string.Concat(
        Events.Where(entry => entry.Name == AssistantSseEvents.Content).Select(entry => (string)entry.Data[AssistantSseEvents.TextField]));

    internal IReadOnlyList<string> Names => Events.Select(entry => entry.Name).ToList();

    internal string? ErrorCode => Events
        .Where(entry => entry.Name == AssistantSseEvents.Error).Select(entry => (string)entry.Data[AssistantSseEvents.CodeField]).SingleOrDefault();

    public Task BeginAsync(CancellationToken cancellationToken)
    {
        Began = true;
        return Task.CompletedTask;
    }

    public Task WriteAsync(AssistantStreamEvent streamEvent, CancellationToken cancellationToken)
    {
        Events.Add(streamEvent);
        if (OnWrite is not null)
        {
            OnWrite(streamEvent);
            cancellationToken.ThrowIfCancellationRequested();
        }

        return Task.CompletedTask;
    }
}
