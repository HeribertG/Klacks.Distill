// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Reads the references the retention purge may act on and applies its decision: the ids are selected first, then rows change by id
/// (<c>Contains</c>), one statement per kind inside one transaction. No tracked entity is used, so nothing the pass holds is touched.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class MessagePurgeRepository(DistillDbContext context) : IMessagePurgeRepository
{
    public Task<List<PurgeCandidate>> ListWithExpiredNoteAsync(DateTime nowUtc, int take, CancellationToken cancellationToken) =>
        (from note in context.MessageNotes.AsNoTracking().Where(NoteExpiry.ExpiredAt(nowUtc))
         join message in context.MessageRefs.AsNoTracking() on note.MessageRefId equals message.Id
         join account in context.SourceAccounts.AsNoTracking() on message.SourceAccountId equals account.Id
         orderby note.ExpiresUtc, note.Id
         select new PurgeCandidate(
             message.Id, message.State, account.Kind, message.ExternalId, message.ReceivedUtc, true, account.UidValidity,
             account.LastSeenUid))
        .Take(take)
        .ToListAsync(cancellationToken);

    public Task<List<PurgeCandidate>> ListWaitingOlderThanAsync(DateTime floorUtc, int take, CancellationToken cancellationToken)
    {
        var chatAccountIds = context.SourceAccounts
            .Where(account => SourceAccountKinds.ChatKinds.Contains(account.Kind))
            .Select(account => account.Id);
        var waiting = context.MessageRefs.AsNoTracking()
            .Where(message => message.State != ProcessingState.Expired
                && !context.MessageNotes.Any(note => note.MessageRefId == message.Id));
        var mail = waiting.Where(message => message.CreatedUtc <= floorUtc && !chatAccountIds.Contains(message.SourceAccountId));
        var chat = waiting.Where(ChatReferenceRetention.TooOldAt(floorUtc))
            .Where(message => chatAccountIds.Contains(message.SourceAccountId)
                && (message.State == ProcessingState.Pending || message.CreatedUtc <= floorUtc));
        return (from message in mail.Concat(chat)
                join account in context.SourceAccounts.AsNoTracking() on message.SourceAccountId equals account.Id
                orderby message.CreatedUtc, message.Id
                select new PurgeCandidate(
                    message.Id, message.State, account.Kind, message.ExternalId, message.ReceivedUtc, false, account.UidValidity,
                    account.LastSeenUid))
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public Task<List<PurgeCandidate>> ListBareMailAsync(int skip, int take, CancellationToken cancellationToken) =>
        (from message in context.MessageRefs.AsNoTracking()
         join account in context.SourceAccounts.AsNoTracking() on message.SourceAccountId equals account.Id
         where message.State == ProcessingState.Expired && account.IsEnabled
         orderby message.CreatedUtc, message.Id
         select new PurgeCandidate(
             message.Id, message.State, account.Kind, message.ExternalId, message.ReceivedUtc, false, account.UidValidity,
             account.LastSeenUid))
        .Skip(skip)
        .Take(take)
        .ToListAsync(cancellationToken);

    public async Task ApplyAsync(
        IReadOnlyCollection<Guid> removeIds, IReadOnlyCollection<Guid> bareIds, IReadOnlyCollection<Guid> noteOnlyIds,
        CancellationToken cancellationToken)
    {
        if (removeIds.Count == 0 && bareIds.Count == 0 && noteOnlyIds.Count == 0)
        {
            return;
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (noteOnlyIds.Count > 0)
        {
            await context.MessageNotes.Where(note => noteOnlyIds.Contains(note.MessageRefId)).ExecuteDeleteAsync(cancellationToken);
        }

        if (bareIds.Count > 0)
        {
            await context.MessageNotes.Where(note => bareIds.Contains(note.MessageRefId)).ExecuteDeleteAsync(cancellationToken);
            await context.MessageRefs.Where(message => bareIds.Contains(message.Id))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(message => message.State, ProcessingState.Expired)
                        .SetProperty(message => message.SenderName, string.Empty)
                        .SetProperty(message => message.SenderAddress, string.Empty)
                        .SetProperty(message => message.Subject, string.Empty)
                        .SetProperty(message => message.ChatThreadTs, (string?)null)
                        .SetProperty(message => message.InternetMessageId, (string?)null)
                        .SetProperty(message => message.ChatContext, (ChatContext?)null)
                        .SetProperty(message => message.ServiceKey, (string?)null)
                        .SetProperty(message => message.ServiceAuthenticity, ServiceAuthenticity.None)
                        .SetProperty(message => message.ServiceReason, (string?)null),
                    cancellationToken);
        }

        if (removeIds.Count > 0)
        {
            await context.MessageRefs.Where(message => removeIds.Contains(message.Id)).ExecuteDeleteAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
