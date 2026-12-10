// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the owner's sender block rules.
/// </summary>
public interface ISenderBlockRuleRepository
{
    /// <summary>Every rule, newest first.</summary>
    Task<IReadOnlyList<SenderBlockRule>> ListAsync(CancellationToken cancellationToken);

    Task AddAsync(SenderBlockRule rule, CancellationToken cancellationToken);

    /// <summary>Changes the subject phrase of one rule (null removes it); false when there is no such rule.</summary>
    Task<bool> UpdateSubjectPhraseAsync(Guid id, string? subjectPhrase, CancellationToken cancellationToken);

    /// <summary>Removes one rule; false when there is no such rule.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Counts one held-back message on the rule in one atomic statement; a rule removed meanwhile is ignored.</summary>
    Task RecordHitAsync(Guid id, DateTime hitUtc, CancellationToken cancellationToken);
}
