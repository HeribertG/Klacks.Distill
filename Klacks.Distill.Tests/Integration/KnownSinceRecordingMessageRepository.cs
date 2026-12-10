// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Wraps the real repository and records the start of every window of stored external ids a pass asks for, in call order;
/// <see cref="BeforeTheRead"/> runs once, after the pass listed the account's references excluded from AI (its last step before the
/// reader is called).
/// </summary>
/// <param name="inner">The real repository that answers every call</param>
internal sealed class KnownSinceRecordingMessageRepository(IMessageRepository inner) : IMessageRepository
{
    internal List<DateTime> KnownSince { get; } = [];

    internal Func<Task>? BeforeTheRead { get; set; }

    public Task<HashSet<string>> ListExternalIdsSinceAsync(Guid accountId, DateTime receivedSinceUtc, CancellationToken cancellationToken)
    {
        KnownSince.Add(receivedSinceUtc);
        return inner.ListExternalIdsSinceAsync(accountId, receivedSinceUtc, cancellationToken);
    }

    public Task<MessageRef?> FindRefAsync(Guid accountId, string externalId, CancellationToken cancellationToken) =>
        inner.FindRefAsync(accountId, externalId, cancellationToken);

    public Task AddRefAsync(MessageRef messageRef, CancellationToken cancellationToken) => inner.AddRefAsync(messageRef, cancellationToken);

    public Task AddChatBacklogRefAsync(MessageRef messageRef, CancellationToken cancellationToken) =>
        inner.AddChatBacklogRefAsync(messageRef, cancellationToken);

    public Task SaveStateAsync(MessageRef messageRef, MessageNote? note, CancellationToken cancellationToken) =>
        inner.SaveStateAsync(messageRef, note, cancellationToken);

    public void DiscardUnsavedChanges() => inner.DiscardUnsavedChanges();

    public Task<PagedList<NoteListItem>> ListNotesAsync(
        NoteListFilter filter, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null) =>
        inner.ListNotesAsync(filter, cancellationToken, hideExpiredAtUtc);

    public Task<NoteListItem?> FindNoteAsync(Guid messageRefId, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null) =>
        inner.FindNoteAsync(messageRefId, cancellationToken, hideExpiredAtUtc);

    public Task<PagedList<FailedMessageItem>> ListFailedAsync(FailedListFilter filter, CancellationToken cancellationToken) =>
        inner.ListFailedAsync(filter, cancellationToken);

    public Task<PagedList<BulkMessageItem>> ListBulkAsync(BulkListFilter filter, CancellationToken cancellationToken) =>
        inner.ListBulkAsync(filter, cancellationToken);

    public Task<List<MessageRef>> ListUncheckedBulkAsync(
        Guid accountId, int maxTries, IReadOnlyCollection<Guid> excludedIds, int take, CancellationToken cancellationToken) =>
        inner.ListUncheckedBulkAsync(accountId, maxTries, excludedIds, take, cancellationToken);

    public Task<List<MessageRef>> ListPendingChatAsync(
        Guid accountId, IReadOnlyCollection<string> excludedExternalIds, DateTime floorUtc, int take, CancellationToken cancellationToken) =>
        inner.ListPendingChatAsync(accountId, excludedExternalIds, floorUtc, take, cancellationToken);

    public async Task<HashSet<string>> ListAiExcludedExternalIdsAsync(
        Guid accountId, IReadOnlyCollection<string>? amongExternalIds, CancellationToken cancellationToken)
    {
        var result = await inner.ListAiExcludedExternalIdsAsync(accountId, amongExternalIds, cancellationToken);
        if (amongExternalIds is null && BeforeTheRead is { } beforeTheRead)
        {
            BeforeTheRead = null;
            await beforeTheRead();
        }

        return result;
    }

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
