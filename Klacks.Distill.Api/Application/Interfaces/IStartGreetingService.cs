// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Greeting;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Composes the start greeting of the assistant.
/// </summary>
public interface IStartGreetingService
{
    /// <summary>
    /// Composes the greeting: the first one of the installation day is full (facts, worded by the model or a template), every further
    /// one is short (a template). Never throws for a model that is missing, slow, refused by the budget or wrong: that is a template
    /// with a reason. A caller that cancels ends it with an <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <param name="language">The language of the interface (de, en, fr or it, already checked)</param>
    /// <param name="sinceUtc">The mark of the owner's last look at the dashboard, when there is one</param>
    /// <param name="cancellationToken">Cancelled when the client goes away</param>
    /// <returns>The greeting, or null when the owner switched the start greeting off</returns>
    Task<StartGreetingResult?> ComposeAsync(string language, DateTimeOffset? sinceUtc, CancellationToken cancellationToken);
}
