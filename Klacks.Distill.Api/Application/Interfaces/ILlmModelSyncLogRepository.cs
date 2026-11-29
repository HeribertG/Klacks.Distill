// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface ILlmModelSyncLogRepository
{
    /// <summary>
    /// Stores the rows and then removes every row beyond the newest <paramref name="keepNewest"/>.
    /// </summary>
    Task AddAsync(IReadOnlyCollection<LlmModelSyncLog> logs, int keepNewest, CancellationToken cancellationToken);

    /// <summary>
    /// The newest rows first.
    /// </summary>
    Task<List<LlmModelSyncLog>> ListNewestAsync(int limit, CancellationToken cancellationToken);
}
