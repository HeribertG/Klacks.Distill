// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores message references and their notes. Every write commits immediately; a database error becomes a
/// <see cref="MessageStorageException"/>. No write turns <see cref="MessageRef.ExcludedFromAi"/> from true to false: the save path
/// puts a cleared flag back to true before it writes (the database refuses such an update as well).
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class MessageRepository(DistillDbContext context) : IMessageRepository
{
    public Task<MessageRef?> FindRefAsync(Guid accountId, string externalId, CancellationToken cancellationToken) =>
        context.MessageRefs.FirstOrDefaultAsync(
            message => message.SourceAccountId == accountId && message.ExternalId == externalId, cancellationToken);

    public async Task AddRefAsync(MessageRef messageRef, CancellationToken cancellationToken)
    {
        context.MessageRefs.Add(messageRef);
        await SaveAsync(cancellationToken);
    }

    public async Task AddChatBacklogRefAsync(MessageRef messageRef, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.MessageRefs.Add(messageRef);
        try
        {
            await SaveAsync(cancellationToken, acceptAllChangesOnSuccess: false);
            await context.SourceAccounts
                .Where(account => account.Id == messageRef.SourceAccountId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(account => account.ChatBacklogTaken, account => account.ChatBacklogTaken + 1), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            context.Entry(messageRef).State = EntityState.Detached;
            throw;
        }

        context.ChangeTracker.AcceptAllChanges();
    }

    public async Task SaveStateAsync(MessageRef messageRef, MessageNote? note, CancellationToken cancellationToken)
    {
        if (note is not null)
        {
            context.MessageNotes.Add(note);
        }

        await SaveAsync(cancellationToken);
    }

    public void DiscardUnsavedChanges()
    {
        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.State = EntityState.Detached;
                    break;
                case EntityState.Modified:
                    entry.CurrentValues.SetValues(entry.OriginalValues);
                    entry.State = EntityState.Unchanged;
                    break;
                case EntityState.Deleted:
                    entry.State = EntityState.Unchanged;
                    break;
            }
        }
    }

    public async Task<PagedList<NoteListItem>> ListNotesAsync(NoteListFilter filter, CancellationToken cancellationToken)
    {
        var rows = from note in context.MessageNotes.AsNoTracking()
                   join message in context.MessageRefs.AsNoTracking() on note.MessageRefId equals message.Id
                   join account in context.SourceAccounts.AsNoTracking() on message.SourceAccountId equals account.Id
                   select new { note, message, account };

        if (filter.MinImportance is { } minImportance)
        {
            rows = rows.Where(row => row.note.Importance >= minImportance);
        }

        if (filter.Kind is { } kind)
        {
            rows = rows.Where(row => row.note.Kind == kind);
        }

        if (filter.AccountId is { } accountId)
        {
            rows = rows.Where(row => row.account.Id == accountId);
        }

        if (filter.HasDeadline is { } hasDeadline)
        {
            rows = hasDeadline ? rows.Where(row => row.note.Deadline != null) : rows.Where(row => row.note.Deadline == null);
        }

        foreach (var term in SearchTerms.Split(filter.Search))
        {
            var pattern = LikePattern.Contains(term);
            rows = rows.Where(row =>
                EF.Functions.ILike(row.note.Topic, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.note.Gist, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.note.ExpectedAction!, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.message.SenderName, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.message.SenderAddress, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.message.Subject, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.account.DisplayName, pattern, LikePattern.EscapeCharacter));
        }

        var total = await rows.CountAsync(cancellationToken);
        var ordered = filter.Sort == NoteSort.Received
            ? rows.OrderByDescending(row => row.message.ReceivedUtc).ThenBy(row => row.message.Id)
            : rows.OrderByDescending(row => row.note.Importance).ThenByDescending(row => row.message.ReceivedUtc).ThenBy(row => row.message.Id);

        var items = await ordered
            .Skip((filter.Page - ListPaging.FirstPage) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(row => new NoteListItem(
                row.message.Id, row.account.Id, row.account.DisplayName, row.message.Platform, row.message.SenderName,
                row.message.SenderAddress, row.message.Subject, row.message.ReceivedUtc, row.note.Topic, row.note.Gist,
                row.note.ExpectedAction, row.note.Deadline, row.note.Importance, row.note.Kind, row.note.Reason,
                row.note.GistKind, row.message.ChatContext, row.note.WithoutAi, null, row.message.SenderIsBot))
            .ToListAsync(cancellationToken);

        return new PagedList<NoteListItem>(items, total, filter.Page, filter.PageSize);
    }

    public async Task<PagedList<FailedMessageItem>> ListFailedAsync(FailedListFilter filter, CancellationToken cancellationToken)
    {
        var rows = from message in context.MessageRefs.AsNoTracking()
                   join account in context.SourceAccounts.AsNoTracking() on message.SourceAccountId equals account.Id
                   where message.State == ProcessingState.Failed
                   select new { message, account };

        foreach (var term in SearchTerms.Split(filter.Search))
        {
            var pattern = LikePattern.Contains(term);
            rows = rows.Where(row =>
                EF.Functions.ILike(row.message.SenderName, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.message.SenderAddress, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.message.Subject, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.account.DisplayName, pattern, LikePattern.EscapeCharacter));
        }

        var total = await rows.CountAsync(cancellationToken);
        var items = await rows
            .OrderByDescending(row => row.message.ReceivedUtc).ThenBy(row => row.message.Id)
            .Skip((filter.Page - ListPaging.FirstPage) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(row => new FailedMessageItem(
                row.message.Id, row.account.Id, row.account.DisplayName, row.message.Platform, row.message.SenderName,
                row.message.SenderAddress, row.message.Subject, row.message.ReceivedUtc, row.message.Attempts, row.message.ExternalId,
                row.message.FailureReason, row.message.ChatContext))
            .ToListAsync(cancellationToken);

        return new PagedList<FailedMessageItem>(items, total, filter.Page, filter.PageSize);
    }

    public async Task<PagedList<BulkMessageItem>> ListBulkAsync(BulkListFilter filter, CancellationToken cancellationToken)
    {
        var rows = from message in context.MessageRefs.AsNoTracking()
                   join account in context.SourceAccounts.AsNoTracking() on message.SourceAccountId equals account.Id
                   where message.State == ProcessingState.Bulk
                   select new { message, account };

        if (filter.WaitingOnly)
        {
            rows = rows.Where(row => row.message.BulkPromoted && !row.message.BulkPreChecked);
        }

        foreach (var term in SearchTerms.Split(filter.Search))
        {
            var pattern = LikePattern.Contains(term);
            rows = rows.Where(row =>
                EF.Functions.ILike(row.message.SenderName, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.message.SenderAddress, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.message.Subject, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.ILike(row.account.DisplayName, pattern, LikePattern.EscapeCharacter));
        }

        var total = await rows.CountAsync(cancellationToken);
        var items = await rows
            .OrderByDescending(row => row.message.ReceivedUtc).ThenBy(row => row.message.Id)
            .Skip((filter.Page - ListPaging.FirstPage) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(row => new BulkMessageItem(
                row.message.Id, row.account.Id, row.account.DisplayName, row.message.Platform, row.message.SenderName,
                row.message.SenderAddress, row.message.Subject, row.message.ReceivedUtc, row.message.BulkPreChecked,
                row.message.BulkPromoted, row.message.ChatContext))
            .ToListAsync(cancellationToken);

        return new PagedList<BulkMessageItem>(items, total, filter.Page, filter.PageSize);
    }

    public Task<List<MessageRef>> ListUncheckedBulkAsync(
        Guid accountId, int maxTries, IReadOnlyCollection<Guid> excludedIds, int take, CancellationToken cancellationToken) =>
        context.MessageRefs.AiEligible()
            .Where(message => message.SourceAccountId == accountId
                && !excludedIds.Contains(message.Id)
                && message.State == ProcessingState.Bulk
                && !message.BulkPreChecked
                && (message.BulkPromoted || message.BulkCheckTries < maxTries))
            .OrderByDescending(message => message.ReceivedUtc)
            .ThenBy(message => message.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

    public Task<List<MessageRef>> ListPendingChatAsync(
        Guid accountId, IReadOnlyCollection<string> excludedExternalIds, int take, CancellationToken cancellationToken) =>
        context.MessageRefs
            .Where(message => message.SourceAccountId == accountId
                && message.ChatContext != null
                && message.State == ProcessingState.Pending
                && !excludedExternalIds.Contains(message.ExternalId))
            .OrderBy(message => message.ReceivedUtc)
            .ThenBy(message => message.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<HashSet<string>> ListExternalIdsSinceAsync(
        Guid accountId, DateTime receivedSinceUtc, CancellationToken cancellationToken)
    {
        var ids = await context.MessageRefs.AsNoTracking()
            .Where(message => message.SourceAccountId == accountId && message.ReceivedUtc >= receivedSinceUtc)
            .Select(message => message.ExternalId)
            .ToListAsync(cancellationToken);
        return ids.ToHashSet(StringComparer.Ordinal);
    }

    public async Task<HashSet<string>> ListAiExcludedExternalIdsAsync(
        Guid accountId, IReadOnlyCollection<string>? amongExternalIds, CancellationToken cancellationToken)
    {
        var query = context.MessageRefs.AsNoTracking().Where(message => message.SourceAccountId == accountId && message.ExcludedFromAi);
        if (amongExternalIds is not null)
        {
            query = query.Where(message => amongExternalIds.Contains(message.ExternalId));
        }

        var ids = await query.Select(message => message.ExternalId).ToListAsync(cancellationToken);
        return ids.ToHashSet(StringComparer.Ordinal);
    }

    private async Task SaveAsync(CancellationToken cancellationToken, bool acceptAllChangesOnSuccess = true)
    {
        KeepAiExclusion();
        try
        {
            await context.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            throw new MessageStorageException(exception);
        }
    }

    public async Task<Dictionary<Guid, NoteLinkSource>> ListLinkSourcesAsync(
        IReadOnlyCollection<Guid> messageRefIds, CancellationToken cancellationToken)
    {
        var rows = await (from message in context.MessageRefs.AsNoTracking()
                          join account in context.SourceAccounts.AsNoTracking() on message.SourceAccountId equals account.Id
                          where messageRefIds.Contains(message.Id)
                          select new { message.Id, account.Kind, account.SlackWorkspaceUrl, message.ExternalId, message.ChatThreadTs })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, row => new NoteLinkSource(row.Kind, row.SlackWorkspaceUrl, row.ExternalId, row.ChatThreadTs));
    }

    private void KeepAiExclusion()
    {
        foreach (var entry in context.ChangeTracker.Entries<MessageRef>().Where(entry => entry.State == EntityState.Modified))
        {
            var excluded = entry.Property(message => message.ExcludedFromAi);
            if (excluded.OriginalValue && !excluded.CurrentValue)
            {
                excluded.CurrentValue = true;
            }
        }
    }
}
