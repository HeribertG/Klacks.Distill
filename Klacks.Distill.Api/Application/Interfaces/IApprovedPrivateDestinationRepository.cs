// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the list of approved private destinations.
/// </summary>
public interface IApprovedPrivateDestinationRepository
{
    /// <summary>Every entry, oldest first.</summary>
    Task<IReadOnlyList<ApprovedPrivateDestination>> ListAsync(CancellationToken cancellationToken);

    Task AddAsync(ApprovedPrivateDestination entry, CancellationToken cancellationToken);

    /// <summary>Changes the port and the note of one entry; false when there is no such entry.</summary>
    Task<bool> UpdateAsync(Guid id, int? port, string? note, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>Removes one entry; false when there is no such entry.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
