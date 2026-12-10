// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the owner's entries of the name list of the speech input. Every write commits at once.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SpeechGlossaryRepository(DistillDbContext context) : ISpeechGlossaryRepository
{
    public async Task<IReadOnlyList<SpeechGlossaryEntry>> ListAsync(CancellationToken cancellationToken) =>
        (await context.SpeechGlossaryEntries.AsNoTracking().ToListAsync(cancellationToken))
            .OrderBy(entry => entry.Term, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Id)
            .ToList();

    public async Task AddAsync(SpeechGlossaryEntry entry, CancellationToken cancellationToken)
    {
        context.SpeechGlossaryEntries.Add(entry);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> UpdateAsync(
        Guid id, string term, IReadOnlyList<string> mishearings, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        var stored = mishearings.ToList();
        return await context.SpeechGlossaryEntries
            .Where(entry => entry.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(entry => entry.Term, term)
                    .SetProperty(entry => entry.Mishearings, stored)
                    .SetProperty(entry => entry.UpdatedUtc, updatedUtc),
                cancellationToken) == 1;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await context.SpeechGlossaryEntries.Where(entry => entry.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;
}
