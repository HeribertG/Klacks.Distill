// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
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

    /// <summary>
    /// Adds the reference of a chat message from before its account's backlog boundary and counts it in the account's backlog count,
    /// both in one transaction, so the count never differs from the stored backlog references.
    /// </summary>
    Task AddChatBacklogRefAsync(MessageRef messageRef, CancellationToken cancellationToken);

    Task SaveStateAsync(MessageRef messageRef, MessageNote? note, CancellationToken cancellationToken);

    /// <summary>
    /// Drops every change that was not saved: added entities are forgotten, changed entities return to the values they
    /// were loaded or last saved with.
    /// </summary>
    void DiscardUnsavedChanges();

    /// <summary>
    /// Lists one page of notes with the header data of their messages, filtered and ordered as the filter says, in the filter's state tab (Open by default); each item carries its computed state and reason.
    /// With <paramref name="hideExpiredAtUtc"/> set, a note whose <c>expires_utc</c> is at or before that time is not listed and not counted.
    /// With <see cref="NoteListFilter.Focus"/> set, the answered page is the one that holds that note in this list (its ids are read
    /// once, in list order); when the note is not in the list, the page of the filter.
    /// </summary>
    /// <param name="filter">Filters, state tab, sort order, page and the note whose page is wanted</param>
    /// <param name="cancellationToken">Cancels the query</param>
    /// <param name="hideExpiredAtUtc">The time at which a note counts as expired; null lists every note</param>
    Task<PagedList<NoteListItem>> ListNotesAsync(
        NoteListFilter filter, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null);

    /// <summary>
    /// The one note of a message reference as the note list shows it, with its computed state and reason (no open link yet), or null
    /// when the reference has no note or, with <paramref name="hideExpiredAtUtc"/> set, its note is expired at that time.
    /// </summary>
    /// <param name="messageRefId">The message reference of the note</param>
    /// <param name="cancellationToken">Cancels the query</param>
    /// <param name="hideExpiredAtUtc">The time at which a note counts as expired; null finds every note</param>
    Task<NoteListItem?> FindNoteAsync(Guid messageRefId, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null);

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

    /// <summary>
    /// Returns tracked chat references of one account that wait to become a note (state pending), oldest received first, flagged
    /// ones included. References whose external id is in <paramref name="excludedExternalIds"/> (handled in the current pass) are left
    /// out before the limit, and so are references received at or before <paramref name="floorUtc"/> (the retention floor: such a
    /// message is never taken, so it waits for the purge and uses no slot of the limit).
    /// </summary>
    /// <param name="accountId">The account whose references are wanted</param>
    /// <param name="excludedExternalIds">External ids handled in this pass</param>
    /// <param name="floorUtc">The retention floor of this pass (<see cref="Domain.Services.RetentionFloor.Of"/>)</param>
    /// <param name="take">Maximum number of entries</param>
    /// <param name="cancellationToken">Cancels the query</param>
    Task<List<MessageRef>> ListPendingChatAsync(
        Guid accountId, IReadOnlyCollection<string> excludedExternalIds, DateTime floorUtc, int take, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the external ids of the references of one account received at or after the given time, in any state.
    /// </summary>
    Task<HashSet<string>> ListExternalIdsSinceAsync(Guid accountId, DateTime receivedSinceUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Returns only the external ids of the account's references that are excluded from AI, narrowed to
    /// <paramref name="amongExternalIds"/> when given. Ids only, no content: they are used to keep excluded messages out of the context
    /// of another message.
    /// </summary>
    Task<HashSet<string>> ListAiExcludedExternalIdsAsync(
        Guid accountId, IReadOnlyCollection<string>? amongExternalIds, CancellationToken cancellationToken);

    /// <summary>
    /// Returns, per message reference id, what an open link may be built from: the account's kind and stored workspace URL and the
    /// reference's external id and thread timestamp, and for a mail the account's id, sign-in kind, login name, server and open-link
    /// state and the reference's Message-ID. Single columns only, never an entity (no secret is read). Display only, never handed to
    /// a model. Unknown ids are left out. Only references that have a note are returned (a failed or skipped reference has none, so it
    /// has no open link). With <paramref name="hideExpiredAtUtc"/> set, a reference whose note's <c>expires_utc</c> is at or before
    /// that time is left out as well, as the note list leaves the note out while the retention purge is on.
    /// </summary>
    /// <param name="messageRefIds">The references whose link sources are wanted</param>
    /// <param name="cancellationToken">Cancels the query</param>
    /// <param name="hideExpiredAtUtc">The time at which a note counts as expired; null returns every reference with a note</param>
    Task<Dictionary<Guid, NoteLinkSource>> ListLinkSourcesAsync(
        IReadOnlyCollection<Guid> messageRefIds, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null);

    /// <summary>
    /// Adds a new reference and its note in ONE transaction (design D5: "stored" means both are committed). The note's
    /// <c>MessageRefId</c> is set from the reference. A reference with the same account and external id that exists already (also one a
    /// racing writer just committed) gives <see cref="NotifiedRefWrite.Duplicate"/>; an account that no longer exists gives
    /// <see cref="NotifiedRefWrite.AccountGone"/>; nothing is written in both cases and nothing stays tracked. Any other refused write
    /// throws <see cref="Domain.Exceptions.MessageStorageException"/> and leaves nothing written and nothing tracked.
    /// </summary>
    Task<NotifiedRefWrite> AddNotifiedRefAsync(MessageRef messageRef, MessageNote note, CancellationToken cancellationToken);

    /// <summary>
    /// Whether a note exists for the reference of this account and external id, read fresh from the database.
    /// </summary>
    Task<bool> HasNoteAsync(Guid accountId, string externalId, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the note of a message its sender deleted for everyone (design S7): the gist becomes <paramref name="templateGist"/> (kind
    /// Template, so no text of the message remains) and the notice <see cref="NoteNotice.DeletedBySender"/>. Only notes made without AI
    /// of references excluded from AI are touched.
    /// </summary>
    /// <returns>False when no such note exists</returns>
    Task<bool> MarkNoteDeletedBySenderAsync(Guid accountId, string externalId, string templateGist, CancellationToken cancellationToken);
}
