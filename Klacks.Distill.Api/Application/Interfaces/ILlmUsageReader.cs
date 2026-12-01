// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The read side of the daily LLM usage: what a read-only skill may ask. <see cref="ILlmUsageRepository"/> adds the writes.
/// </summary>
public interface ILlmUsageReader
{
    /// <summary>
    /// Input and output tokens stored for the day.
    /// </summary>
    Task<int> GetTotalTokensAsync(DateOnly day, CancellationToken cancellationToken);

    /// <summary>
    /// Web searches stored for the day.
    /// </summary>
    Task<int> GetWebSearchCountAsync(DateOnly day, CancellationToken cancellationToken);
}
