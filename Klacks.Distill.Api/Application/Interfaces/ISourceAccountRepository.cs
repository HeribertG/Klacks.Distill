// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing: every write is saved immediately, because the main caller is the background
/// pipeline, which has no request to commit at.
/// </summary>
public interface ISourceAccountRepository
{
    Task AddAsync(SourceAccount account, CancellationToken cancellationToken);

    Task<List<SourceAccount>> ListAsync(CancellationToken cancellationToken);

    Task<List<SourceAccount>> ListEnabledAsync(CancellationToken cancellationToken);

    Task SaveSyncStateAsync(
        Guid accountId, long? uidValidity, long? lastSeenUid, string? error, DateTime syncUtc, CancellationToken cancellationToken);
}
