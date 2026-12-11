// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Reads and writes the rows of <c>approved_private_destination</c>; every write commits on its own.
/// </summary>
/// <param name="context">The database context</param>
public sealed class ApprovedPrivateDestinationRepository(DistillDbContext context) : IApprovedPrivateDestinationRepository
{
    public async Task<IReadOnlyList<ApprovedPrivateDestination>> ListAsync(CancellationToken cancellationToken) =>
        await context.ApprovedPrivateDestinations.AsNoTracking()
            .OrderBy(entry => entry.CreatedUtc)
            .ThenBy(entry => entry.Id)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(ApprovedPrivateDestination entry, CancellationToken cancellationToken)
    {
        context.ApprovedPrivateDestinations.Add(entry);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> UpdateAsync(Guid id, int? port, string? note, DateTime updatedUtc, CancellationToken cancellationToken) =>
        await context.ApprovedPrivateDestinations.Where(entry => entry.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(entry => entry.Port, port)
                    .SetProperty(entry => entry.Note, note)
                    .SetProperty(entry => entry.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await context.ApprovedPrivateDestinations.Where(entry => entry.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;
}
