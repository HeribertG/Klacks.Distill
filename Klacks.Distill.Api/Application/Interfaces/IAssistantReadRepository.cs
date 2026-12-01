// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The only way a skill reads message data for the assistant model. Every list, search and lookup returns eligible rows only: the
/// reference is not excluded from AI and its account's effective mode is Distill. A gist that is a preview of the original message is
/// withheld. Lists are cut to <see cref="Constants.AssistantDefaults.MaxListItems"/>. The dictionary values are the one exception:
/// they cover every reference, are used only to mask text locally and never reach a model.
/// </summary>
public interface IAssistantReadRepository
{
    Task<IReadOnlyList<AssistantNoteItem>> ListNotesAsync(AssistantNoteQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantNoteItem>> SearchNotesAsync(string words, AssistantNoteQuery query, CancellationToken cancellationToken);

    Task<AssistantNoteItem?> FindNoteAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantFailedItem>> ListFailedAsync(int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantBulkItem>> ListBulkAsync(int take, CancellationToken cancellationToken);

    Task<AssistantNoteCounts> CountNotesByStateAsync(CancellationToken cancellationToken);

    Task<AssistantDictionaryValues> ListDictionaryValuesAsync(int maxNames, CancellationToken cancellationToken);
}
