// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Wraps the real repository and makes the first reference add or the first note save fail for real: it hands the
/// inner repository an entity that breaks a column limit, so the database rejects it and the entity stays tracked.
/// </summary>
/// <param name="inner">The real repository that stores everything else</param>
/// <param name="failureKind">Which first write is poisoned</param>
internal sealed class FailOnceMessageRepository(IMessageRepository inner, FailOnceMessageRepository.Target failureKind) : IMessageRepository
{
    private const char Filler = 'x';
    private const int OverLimitMargin = 100;

    private bool _failed;

    internal enum Target
    {
        FirstRefAdd,
        FirstNoteSave,
    }

    public Task<MessageRef?> FindRefAsync(Guid accountId, string externalId, CancellationToken cancellationToken) =>
        inner.FindRefAsync(accountId, externalId, cancellationToken);

    public Task AddRefAsync(MessageRef messageRef, CancellationToken cancellationToken)
    {
        if (failureKind != Target.FirstRefAdd || _failed)
        {
            return inner.AddRefAsync(messageRef, cancellationToken);
        }

        _failed = true;
        messageRef.ExternalId = new string(Filler, FieldLimits.ExternalIdLength + OverLimitMargin);
        return inner.AddRefAsync(messageRef, cancellationToken);
    }

    public Task SaveStateAsync(MessageRef messageRef, MessageNote? note, CancellationToken cancellationToken)
    {
        if (failureKind == Target.FirstNoteSave && !_failed && note is not null)
        {
            _failed = true;
            note.Topic = new string(Filler, FieldLimits.TopicLength + OverLimitMargin);
        }

        return inner.SaveStateAsync(messageRef, note, cancellationToken);
    }

    public void DiscardUnsavedChanges() => inner.DiscardUnsavedChanges();

    public Task<PagedList<FailedMessageItem>> ListFailedAsync(FailedListFilter paging, CancellationToken cancellationToken) =>
        inner.ListFailedAsync(paging, cancellationToken);

    public Task<PagedList<BulkMessageItem>> ListBulkAsync(BulkListFilter filter, CancellationToken cancellationToken) =>
        inner.ListBulkAsync(filter, cancellationToken);

    public Task<List<MessageRef>> ListUncheckedBulkAsync(
        Guid accountId, int maxTries, IReadOnlyCollection<Guid> excludedIds, int take, CancellationToken cancellationToken) =>
        inner.ListUncheckedBulkAsync(accountId, maxTries, excludedIds, take, cancellationToken);

    public Task<PagedList<NoteListItem>> ListNotesAsync(NoteListFilter filter, CancellationToken cancellationToken) =>
        inner.ListNotesAsync(filter, cancellationToken);

    public Task<List<MessageRef>> ListPendingChatAsync(
        Guid accountId, IReadOnlyCollection<string> excludedExternalIds, int take, CancellationToken cancellationToken) =>
        inner.ListPendingChatAsync(accountId, excludedExternalIds, take, cancellationToken);

    public Task<HashSet<string>> ListExternalIdsSinceAsync(Guid accountId, DateTime receivedSinceUtc, CancellationToken cancellationToken) =>
        inner.ListExternalIdsSinceAsync(accountId, receivedSinceUtc, cancellationToken);

    public Task<HashSet<string>> ListAiExcludedExternalIdsAsync(
        Guid accountId, IReadOnlyCollection<string>? amongExternalIds, CancellationToken cancellationToken) =>
        inner.ListAiExcludedExternalIdsAsync(accountId, amongExternalIds, cancellationToken);

    public Task<Dictionary<Guid, NoteLinkSource>> ListLinkSourcesAsync(IReadOnlyCollection<Guid> messageRefIds, CancellationToken cancellationToken) =>
        inner.ListLinkSourcesAsync(messageRefIds, cancellationToken);
}
