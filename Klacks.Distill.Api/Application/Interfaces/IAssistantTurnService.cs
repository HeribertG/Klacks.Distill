// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Runs one assistant turn: the owner's message, the model's answer and its read-only skill calls, streamed to a sink.
/// </summary>
public interface IAssistantTurnService
{
    /// <summary>
    /// Runs the turn. A turn that cannot start (an invalid message, another turn running, no usable model) answers its code at once and
    /// never touches the sink; once it has started, every failure is an error event and the answer is null. When the caller cancels,
    /// the turn ends with an <see cref="OperationCanceledException"/>, sends no event and stores nothing.
    /// </summary>
    /// <param name="request">The owner's message</param>
    /// <param name="sink">Receives the events of the turn</param>
    /// <param name="cancellationToken">Cancelled when the owner stops the turn or the client goes away</param>
    /// <returns>The reason the turn was refused before it started, or null when it started</returns>
    Task<AssistantErrorCode?> RunAsync(AssistantTurnRequest request, IAssistantEventSink sink, CancellationToken cancellationToken);
}
