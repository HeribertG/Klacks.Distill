// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the owner's entries of the name list of the speech input.
/// </summary>
public interface ISpeechGlossaryRepository
{
    /// <summary>Every entry, ordered by term.</summary>
    Task<IReadOnlyList<SpeechGlossaryEntry>> ListAsync(CancellationToken cancellationToken);

    Task AddAsync(SpeechGlossaryEntry entry, CancellationToken cancellationToken);

    /// <summary>Changes the term and the mishearings of one entry; false when there is no such entry.</summary>
    Task<bool> UpdateAsync(Guid id, string term, IReadOnlyList<string> mishearings, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>Removes one entry; false when there is no such entry.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
