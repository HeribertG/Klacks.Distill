// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the sign-in log (<c>sign_in_event</c>): rows are added, listed for the owner newest first, read for the
/// security alerts (since a moment, or by id) and swept after the retention time.
/// </summary>
public interface ISignInEventRepository
{
    Task AddAsync(SignInEvent entry, CancellationToken cancellationToken);

    /// <summary>One page of the log, the newest first.</summary>
    /// <param name="page">The page, from 1</param>
    /// <param name="pageSize">Rows per page</param>
    Task<PagedList<SignInEvent>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>
    /// The rows that occurred at or after <paramref name="sinceUtc"/> and are a security alert (filtered in the database by
    /// <see cref="Domain.Services.SecurityAlertTriggers"/>), the oldest first.
    /// </summary>
    /// <param name="sinceUtc">The earliest moment of a row</param>
    Task<IReadOnlyList<SignInEvent>> ListAlertsSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken);

    /// <summary>The rows with these ids that still exist.</summary>
    /// <param name="ids">The ids of the rows</param>
    Task<IReadOnlyList<SignInEvent>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Deletes the rows older than <paramref name="cutoffUtc"/> and returns how many.</summary>
    /// <param name="cutoffUtc">Rows that occurred before this moment are removed</param>
    Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
