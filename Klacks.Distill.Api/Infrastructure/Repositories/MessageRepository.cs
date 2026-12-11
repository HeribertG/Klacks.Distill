// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores message references and their notes. Every write commits immediately; a database error becomes a
/// <see cref="MessageStorageException"/>. No write turns <see cref="MessageRef.ExcludedFromAi"/> from true to false: the save path
/// puts a cleared flag back to true before it writes (the database refuses such an update as well). <see cref="AddNotifiedRefAsync"/>
/// commits a linked-device reference and its note together or not at all; a duplicate or a removed account is an answer there, not an
/// exception.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class MessageRepository(DistillDbContext context) : IMessageRepository
{
    private const string ExternalIdIndexName = "ix_message_ref_source_account_id_external_id";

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

    public async Task<PagedList<NoteListItem>> ListNotesAsync(
        NoteListFilter filter, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null)
    {
        var filtered = NoteRowQuery.Filtered(context, filter);
        if (hideExpiredAtUtc is { } atUtc)
        {
            filtered = NoteRowQuery.NotExpiredAt(filtered, atUtc);
        }

        var rows = NoteRowQuery.InState(filtered, filter.State);
        var total = await rows.CountAsync(cancellationToken);
        var ordered = filter.Sort == NoteSort.Received
            ? rows.OrderByDescending(row => row.Message.ReceivedUtc).ThenBy(row => row.Message.Id)
            : rows.OrderByDescending(row => row.Note.Importance).ThenByDescending(row => row.Message.ReceivedUtc).ThenBy(row => row.Message.Id);

        var pageNumber = filter.Focus is { } focus
            ? await PageHoldingAsync(ordered, focus, filter.PageSize, cancellationToken) ?? filter.Page
            : filter.Page;
        var page = await ProjectAsync(
            ordered.Skip((pageNumber - ListPaging.FirstPage) * filter.PageSize).Take(filter.PageSize), cancellationToken);
        return new PagedList<NoteListItem>(page, total, pageNumber, filter.PageSize);
    }

    private static async Task<int?> PageHoldingAsync(
        IQueryable<NoteRow> ordered, Guid messageRefId, int pageSize, CancellationToken cancellationToken)
    {
        var ids = await ordered.Select(row => row.Message.Id).ToListAsync(cancellationToken);
        var index = ids.IndexOf(messageRefId);
        return index < 0 ? null : index / pageSize + ListPaging.FirstPage;
    }

    public async Task<NoteListItem?> FindNoteAsync(Guid messageRefId, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null)
    {
        var rows = NoteRowQuery.All(context).Where(row => row.Message.Id == messageRefId);
        if (hideExpiredAtUtc is { } atUtc)
        {
            rows = NoteRowQuery.NotExpiredAt(rows, atUtc);
        }

        return (await ProjectAsync(rows, cancellationToken)).SingleOrDefault();
    }

    private static async Task<List<NoteListItem>> ProjectAsync(IQueryable<NoteRow> rows, CancellationToken cancellationToken)
    {
        var page = await rows
            .Select(row => new
            {
                Item = new NoteListItem(
                    row.Message.Id, row.Account.Id, row.Account.DisplayName, row.Message.Platform, row.Message.SenderName,
                    row.Message.SenderAddress, row.Message.Subject, row.Message.ReceivedUtc, row.Note.Topic, row.Note.Gist,
                    row.Note.ExpectedAction, row.Note.Deadline, row.Note.Importance, row.Note.Kind, row.Note.Reason,
                    row.Note.GistKind, row.Message.ChatContext, row.Note.WithoutAi, null, row.Message.SenderIsBot,
                    NoteState.Open, null, row.Note.DoneUtc, row.Note.KeptOpenUtc, row.Note.SourceReadState, row.Note.SourceReadUtc,
                    null, null, row.Message.ServiceKey, null,
                    row.Message.ServiceKey == null ? null : (ServiceAuthenticity?)row.Message.ServiceAuthenticity, row.Note.Notice,
                    null,
                    row.Account.Kind == SourceKind.Imap
                    && (row.Account.AuthKind == SourceAuthKind.Password || row.Account.AuthKind == SourceAuthKind.MicrosoftOAuth)),
                Facts = new NoteStateFacts(
                    row.Note.DoneUtc, row.Note.KeptOpenUtc, row.Note.SourceReadState, row.Account.StepBackWhenRead,
                    row.Note.ExpectedAction, row.Note.Deadline, row.Note.SourceAnswered, row.Account.StepBackWhenAnswered),
            })
            .ToListAsync(cancellationToken);

        return page.Select(row => WithState(row.Item, NoteStateRule.Evaluate(row.Facts))).ToList();
    }

    private static NoteListItem WithState(NoteListItem item, NoteStateVerdict verdict) =>
        item with { State = verdict.State, StateReason = verdict.Reason };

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
                row.message.FailureReason, row.message.ChatContext, row.message.ServiceKey,
                row.message.ServiceKey == null ? null : (ServiceAuthenticity?)row.message.ServiceAuthenticity))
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
                row.message.BulkPromoted, row.message.ChatContext, row.message.ServiceKey,
                row.message.ServiceKey == null ? null : (ServiceAuthenticity?)row.message.ServiceAuthenticity))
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
        Guid accountId, IReadOnlyCollection<string> excludedExternalIds, DateTime floorUtc, int take, CancellationToken cancellationToken) =>
        context.MessageRefs
            .Where(ChatReferenceRetention.NotTooOldAt(floorUtc))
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
        IReadOnlyCollection<Guid> messageRefIds, CancellationToken cancellationToken, DateTime? hideExpiredAtUtc = null)
    {
        var withNote = context.MessageRefs.AsNoTracking()
            .Where(message => messageRefIds.Contains(message.Id) && context.MessageNotes.Any(note => note.MessageRefId == message.Id));
        if (hideExpiredAtUtc is { } atUtc)
        {
            var expired = context.MessageNotes.Where(NoteExpiry.ExpiredAt(atUtc)).Select(note => note.MessageRefId);
            withNote = withNote.Where(message => !expired.Contains(message.Id));
        }

        var rows = await (from message in withNote
                          join account in context.SourceAccounts.AsNoTracking() on message.SourceAccountId equals account.Id
                          select new
                          {
                              message.Id, account.Kind, account.SlackWorkspaceUrl, message.ExternalId, message.ChatThreadTs,
                              AccountId = account.Id, account.AuthKind, account.UserName, account.Host, message.InternetMessageId,
                              account.MailOpenLinkState, message.ServiceAuthenticity, account.MailOpenLinksDeclined,
                          })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, row => new NoteLinkSource(
            row.Kind, row.SlackWorkspaceUrl, row.ExternalId, row.ChatThreadTs, row.AccountId, row.AuthKind, row.UserName, row.Host,
            row.InternetMessageId, row.MailOpenLinkState, row.ServiceAuthenticity, row.MailOpenLinksDeclined));
    }

    public async Task<NotifiedRefWrite> AddNotifiedRefAsync(MessageRef messageRef, MessageNote note, CancellationToken cancellationToken)
    {
        note.MessageRefId = messageRef.Id;
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.MessageRefs.Add(messageRef);
        context.MessageNotes.Add(note);
        try
        {
            KeepAiExclusion();
            await context.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            Detach(messageRef, note);
            return exception.InnerException switch
            {
                PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: ExternalIdIndexName } => NotifiedRefWrite.Duplicate,
                PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } => NotifiedRefWrite.AccountGone,
                _ => throw new MessageStorageException(exception),
            };
        }
        catch
        {
            Detach(messageRef, note);
            throw;
        }

        context.ChangeTracker.AcceptAllChanges();
        return NotifiedRefWrite.Added;
    }

    public Task<bool> HasNoteAsync(Guid accountId, string externalId, CancellationToken cancellationToken) =>
        (from note in context.MessageNotes.AsNoTracking()
         join message in context.MessageRefs.AsNoTracking() on note.MessageRefId equals message.Id
         where message.SourceAccountId == accountId && message.ExternalId == externalId
         select note.Id).AnyAsync(cancellationToken);

    public async Task<bool> MarkNoteDeletedBySenderAsync(
        Guid accountId, string externalId, string templateGist, CancellationToken cancellationToken)
    {
        var refIds = context.MessageRefs
            .Where(message => message.SourceAccountId == accountId && message.ExternalId == externalId && message.ExcludedFromAi)
            .Select(message => message.Id);
        var updated = await context.MessageNotes
            .Where(note => refIds.Contains(note.MessageRefId) && note.WithoutAi)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(note => note.Gist, templateGist)
                    .SetProperty(note => note.GistKind, NoteGistKind.Template)
                    .SetProperty(note => note.Notice, NoteNotice.DeletedBySender),
                cancellationToken);
        return updated > 0;
    }

    private void Detach(MessageRef messageRef, MessageNote note)
    {
        context.Entry(note).State = EntityState.Detached;
        context.Entry(messageRef).State = EntityState.Detached;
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
