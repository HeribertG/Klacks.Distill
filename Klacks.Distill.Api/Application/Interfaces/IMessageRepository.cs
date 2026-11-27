// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing: every write is saved immediately. <see cref="FindRefAsync"/> returns a tracked
/// entity; change it and call <see cref="SaveStateAsync"/> to persist the change, optionally with a note.
/// A write the database refuses throws <see cref="Domain.Exceptions.MessageStorageException"/> and leaves the
/// refused change tracked; <see cref="DiscardUnsavedChanges"/> drops it so later writes in the same scope are not blocked by it.
/// </summary>
public interface IMessageRepository
{
    Task<MessageRef?> FindRefAsync(Guid accountId, string externalId, CancellationToken cancellationToken);

    Task AddRefAsync(MessageRef messageRef, CancellationToken cancellationToken);

    Task SaveStateAsync(MessageRef messageRef, MessageNote? note, CancellationToken cancellationToken);

    /// <summary>
    /// Drops every change that was not saved: added entities are forgotten, changed entities return to the values they
    /// were loaded or last saved with.
    /// </summary>
    void DiscardUnsavedChanges();

    /// <summary>
    /// Lists one page of notes with the header data of their messages, filtered and ordered as the filter says.
    /// </summary>
    Task<PagedList<NoteListItem>> ListNotesAsync(NoteListFilter filter, CancellationToken cancellationToken);

    /// <summary>
    /// Lists one page of the references marked failed, newest received first, narrowed by the search text. <c>TotalCount</c> counts all matches.
    /// </summary>
    /// <param name="filter">Search text, page and page size</param>
    Task<PagedList<FailedMessageItem>> ListFailedAsync(FailedListFilter filter, CancellationToken cancellationToken);

    /// <summary>
    /// Lists one page of the references stored as bulk mail, newest received first. A bulk message that was promoted to a note is not
    /// listed; one that was judged worth a look and still waits to become a note is listed as promoted and not pre-checked.
    /// <c>TotalCount</c> counts all matches.
    /// </summary>
    /// <param name="filter">Waiting-only switch, search text, page and page size</param>
    Task<PagedList<BulkMessageItem>> ListBulkAsync(BulkListFilter filter, CancellationToken cancellationToken);

    /// <summary>
    /// Returns tracked references of one account that are stored as bulk mail, not marked checked, and either promoted (judged worth a
    /// look, waiting to be read again and distilled) or with fewer than <paramref name="maxTries"/> check tries, newest received first.
    /// </summary>
    /// <param name="accountId">The account whose references are wanted</param>
    /// <param name="maxTries">References that are not promoted and have this many check tries or more are left out</param>
    /// <param name="excludedIds">References left out before the limit is applied (those stored in the current pass)</param>
    /// <param name="take">Maximum number of entries</param>
    Task<List<MessageRef>> ListUncheckedBulkAsync(
        Guid accountId, int maxTries, IReadOnlyCollection<Guid> excludedIds, int take, CancellationToken cancellationToken);
}
