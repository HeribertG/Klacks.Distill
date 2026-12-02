// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The only way a skill reads message data for the assistant model. Every list, search and lookup returns eligible rows only: the
/// reference is not excluded from AI and its account's effective mode is Distill. A gist that is a preview of the original message is
/// withheld. Lists are cut to <see cref="Constants.AssistantDefaults.MaxListItems"/>; the count methods give the full number of the
/// same eligible rows (a list's total, the notes per state under the other filters), never content. The masking dictionary reads from
/// <see cref="IAssistantDictionarySource"/>, never from here.
/// </summary>
public interface IAssistantReadRepository
{
    Task<IReadOnlyList<AssistantNoteItem>> ListNotesAsync(AssistantNoteQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantNoteItem>> SearchNotesAsync(string words, AssistantNoteQuery query, CancellationToken cancellationToken);

    Task<AssistantNoteItem?> FindNoteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Returns those of the given note ids whose note the assistant may see and has the fact set (done or kept open), in one read.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListNoteIdsWithFactAsync(IReadOnlyCollection<Guid> ids, NoteFact fact, CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantFailedItem>> ListFailedAsync(int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantBulkItem>> ListBulkAsync(int take, CancellationToken cancellationToken);

    Task<AssistantNoteCounts> CountNotesByStateAsync(CancellationToken cancellationToken);

    Task<AssistantNoteCounts> CountNotesByStateAsync(AssistantNoteQuery filters, CancellationToken cancellationToken);

    Task<int> CountNotesAsync(AssistantNoteQuery query, CancellationToken cancellationToken);

    Task<int> CountSearchMatchesAsync(string words, AssistantNoteQuery query, CancellationToken cancellationToken);

    Task<int> CountFailedAsync(CancellationToken cancellationToken);

    Task<int> CountBulkAsync(CancellationToken cancellationToken);
}
