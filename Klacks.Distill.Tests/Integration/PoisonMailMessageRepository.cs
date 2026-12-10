// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Wraps the real repository and makes the database refuse, in every pass, the reference of each mail named in
/// <see cref="PoisonedExternalIds"/> as the mail pass builds it from the mail (it carries the subject): the entity handed on breaks a
/// column limit, so the database rejects it for real and the entity stays tracked. A reference without text for the same external id
/// (how a skipped mail is recorded) is stored normally. <see cref="ThrownOnCapture"/> makes the capture of a mail (the add of a
/// pending reference) throw the given exception instead, so that a failure of any class is raised while that one mail is processed;
/// the add of a reference already marked failed (how a skipped mail is recorded) is not affected. <see cref="ThrownOnFailedAdd"/> makes
/// every add of a reference already marked failed (the header form and the bare form of a skipped mail) throw the given exception and
/// counts those adds in <see cref="RefusedFailedAdds"/>.
/// </summary>
/// <param name="inner">The real repository that stores everything else</param>
internal sealed class PoisonMailMessageRepository(IMessageRepository inner) : IMessageRepository
{
    private const char Filler = 'x';
    private const int OverLimitMargin = 100;

    internal HashSet<string> PoisonedExternalIds { get; } = new(StringComparer.Ordinal);

    internal Dictionary<string, Exception> ThrownOnCapture { get; } = new(StringComparer.Ordinal);

    internal int RefusedAdds { get; private set; }

    internal Exception? ThrownOnFailedAdd { get; set; }

    internal int RefusedFailedAdds { get; private set; }

    public Task<MessageRef?> FindRefAsync(Guid accountId, string externalId, CancellationToken cancellationToken) =>
        inner.FindRefAsync(accountId, externalId, cancellationToken);

    public Task AddRefAsync(MessageRef messageRef, CancellationToken cancellationToken)
    {
        if (messageRef.State == ProcessingState.Pending && ThrownOnCapture.TryGetValue(messageRef.ExternalId, out var thrown))
        {
            return Task.FromException(thrown);
        }

        if (messageRef.State == ProcessingState.Failed && ThrownOnFailedAdd is { } refused)
        {
            RefusedFailedAdds++;
            return Task.FromException(refused);
        }

        if (PoisonedExternalIds.Contains(messageRef.ExternalId) && messageRef.Subject.Length > 0)
        {
            RefusedAdds++;
            messageRef.ExternalId = new string(Filler, FieldLimits.ExternalIdLength + OverLimitMargin);
        }

        return inner.AddRefAsync(messageRef, cancellationToken);
    }

    public Task AddChatBacklogRefAsync(MessageRef messageRef, CancellationToken cancellationToken) =>
        inner.AddChatBacklogRefAsync(messageRef, cancellationToken);

    public Task SaveStateAsync(MessageRef messageRef, MessageNote? note, CancellationToken cancellationToken) =>
        inner.SaveStateAsync(messageRef, note, cancellationToken);

    public void DiscardUnsavedChanges() => inner.DiscardUnsavedChanges();

    public Task<PagedList<FailedMessageItem>> ListFailedAsync(FailedListFilter paging, CancellationToken cancellationToken) =>
        inner.ListFailedAsync(paging, cancellationToken);

    public Task<PagedList<BulkMessageItem>> ListBulkAsync(BulkListFilter filter, CancellationToken cancellationToken) =>
        inner.ListBulkAsync(filter, cancellationToken);

    public Task<List<MessageRef>> ListUncheckedBulkAsync(
        Guid accountId, int maxTries, IReadOnlyCollection<Guid> excludedIds, int take, CancellationToken cancellationToken) =>
        inner.ListUncheckedBulkAsync(accountId, maxTries, excludedIds, take, cancellationToken);

    public Task<PagedList<NoteListItem>> ListNotesAsync(
        NoteListFilter filter, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null) =>
        inner.ListNotesAsync(filter, cancellationToken, hideExpiredAtUtc);

    public Task<NoteListItem?> FindNoteAsync(Guid messageRefId, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null) =>
        inner.FindNoteAsync(messageRefId, cancellationToken, hideExpiredAtUtc);

    public Task<List<MessageRef>> ListPendingChatAsync(
        Guid accountId, IReadOnlyCollection<string> excludedExternalIds, DateTime floorUtc, int take, CancellationToken cancellationToken) =>
        inner.ListPendingChatAsync(accountId, excludedExternalIds, floorUtc, take, cancellationToken);

    public Task<HashSet<string>> ListExternalIdsSinceAsync(Guid accountId, DateTime receivedSinceUtc, CancellationToken cancellationToken) =>
        inner.ListExternalIdsSinceAsync(accountId, receivedSinceUtc, cancellationToken);

    public Task<HashSet<string>> ListAiExcludedExternalIdsAsync(
        Guid accountId, IReadOnlyCollection<string>? amongExternalIds, CancellationToken cancellationToken) =>
        inner.ListAiExcludedExternalIdsAsync(accountId, amongExternalIds, cancellationToken);

    public Task<Dictionary<Guid, NoteLinkSource>> ListLinkSourcesAsync(
        IReadOnlyCollection<Guid> messageRefIds, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null) =>
        inner.ListLinkSourcesAsync(messageRefIds, cancellationToken, hideExpiredAtUtc);

    public Task<NotifiedRefWrite> AddNotifiedRefAsync(MessageRef messageRef, MessageNote note, CancellationToken cancellationToken) =>
        inner.AddNotifiedRefAsync(messageRef, note, cancellationToken);

    public Task<bool> HasNoteAsync(Guid accountId, string externalId, CancellationToken cancellationToken) =>
        inner.HasNoteAsync(accountId, externalId, cancellationToken);

    public Task<bool> MarkNoteDeletedBySenderAsync(
        Guid accountId, string externalId, string templateGist, CancellationToken cancellationToken) =>
        inner.MarkNoteDeletedBySenderAsync(accountId, externalId, templateGist, cancellationToken);
}
