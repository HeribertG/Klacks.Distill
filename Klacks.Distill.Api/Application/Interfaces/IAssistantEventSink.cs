// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Where the events of an assistant turn go. Begin is called once, after the turn was accepted and before the first event, so the
/// transport can send its headers only then; a turn that is refused never touches the sink.
/// </summary>
public interface IAssistantEventSink
{
    Task BeginAsync(CancellationToken cancellationToken);

    Task WriteAsync(AssistantStreamEvent streamEvent, CancellationToken cancellationToken);
}
