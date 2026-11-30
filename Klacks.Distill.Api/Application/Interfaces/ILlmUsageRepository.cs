// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing token counter per day, used for the daily budget, with the number of web searches of the day.
/// </summary>
public interface ILlmUsageRepository
{
    Task<int> GetTotalTokensAsync(DateOnly day, CancellationToken cancellationToken);

    Task AddAsync(DateOnly day, int inputTokens, int outputTokens, CancellationToken cancellationToken);

    Task<int> GetWebSearchCountAsync(DateOnly day, CancellationToken cancellationToken);

    /// <summary>
    /// Adds the tokens like <see cref="AddAsync"/> and counts one web search for the day, in one statement.
    /// </summary>
    /// <param name="day">The installation's day</param>
    /// <param name="inputTokens">Input tokens to add</param>
    /// <param name="outputTokens">Output tokens to add</param>
    Task AddWebSearchAsync(DateOnly day, int inputTokens, int outputTokens, CancellationToken cancellationToken);
}
