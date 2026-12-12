// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Talks to the local cleanup service (an OpenAI-compatible llama.cpp server).
/// </summary>
public interface ILocalCleanupClient
{
    /// <summary>
    /// One chat completion. Any failure gives <see cref="SpeechCleanupCompletion.Failed"/>; a cancellation of the token is passed on as
    /// an <see cref="OperationCanceledException"/>, so the caller can tell its own time limit from a failure.
    /// </summary>
    /// <param name="serviceUrl">The normalised address of the service</param>
    /// <param name="request">The messages and the sampling of the call</param>
    /// <param name="cancellationToken">Ends the call</param>
    Task<SpeechCleanupCompletion> CompleteAsync(string serviceUrl, SpeechCleanupRequest request, CancellationToken cancellationToken);

    /// <summary>True when the service answers its health check with success within a short time.</summary>
    /// <param name="serviceUrl">The normalised address of the service</param>
    /// <param name="cancellationToken">Ends the check</param>
    Task<bool> IsReadyAsync(string serviceUrl, CancellationToken cancellationToken);
}
