// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The list of approved private destinations in memory for handler tests.
/// </summary>
internal sealed class InMemoryApprovedPrivateDestinationRepository : IApprovedPrivateDestinationRepository
{
    internal List<ApprovedPrivateDestination> Rows { get; } = [];

    public Task<IReadOnlyList<ApprovedPrivateDestination>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ApprovedPrivateDestination>>([.. Rows.OrderBy(row => row.CreatedUtc).ThenBy(row => row.Id)]);

    public Task AddAsync(ApprovedPrivateDestination entry, CancellationToken cancellationToken)
    {
        Rows.Add(entry);
        return Task.CompletedTask;
    }

    public Task<bool> UpdateAsync(Guid id, int? port, string? note, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        var row = Rows.FirstOrDefault(candidate => candidate.Id == id);
        if (row is null)
        {
            return Task.FromResult(false);
        }

        (row.Port, row.Note, row.UpdatedUtc) = (port, note, updatedUtc);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.RemoveAll(row => row.Id == id) == 1);
}
