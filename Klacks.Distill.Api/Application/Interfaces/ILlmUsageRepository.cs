// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing token counter per day, used for the daily budget.
/// </summary>
public interface ILlmUsageRepository
{
    Task<int> GetTotalTokensAsync(DateOnly day, CancellationToken cancellationToken);

    Task AddAsync(DateOnly day, int inputTokens, int outputTokens, CancellationToken cancellationToken);
}
