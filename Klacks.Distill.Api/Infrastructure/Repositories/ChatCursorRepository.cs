// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the chat cursors of an account. Every write commits immediately. The given cursor objects are copied, never tracked, so
/// the caller can keep changing them.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class ChatCursorRepository(DistillDbContext context) : IChatCursorRepository
{
    private const string ForeignCursorMessage = "Every cursor must belong to the account whose cursors are replaced.";

    public Task<List<ChatCursor>> ListAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.ChatCursors.AsNoTracking()
            .Where(cursor => cursor.SourceAccountId == accountId)
            .OrderBy(cursor => cursor.CursorKind).ThenBy(cursor => cursor.ConversationId).ThenBy(cursor => cursor.ThreadTs)
            .ToListAsync(cancellationToken);

    public async Task ReplaceAsync(Guid accountId, IReadOnlyList<ChatCursor> cursors, CancellationToken cancellationToken)
    {
        if (cursors.Any(cursor => cursor.SourceAccountId != accountId))
        {
            throw new ArgumentException(ForeignCursorMessage, nameof(cursors));
        }

        var incoming = cursors.ToDictionary(cursor => cursor.Id);
        var stored = await context.ChatCursors.Where(cursor => cursor.SourceAccountId == accountId).ToListAsync(cancellationToken);
        foreach (var cursor in stored)
        {
            if (incoming.Remove(cursor.Id, out var update))
            {
                context.Entry(cursor).CurrentValues.SetValues(update);
            }
            else
            {
                context.ChatCursors.Remove(cursor);
            }
        }

        foreach (var added in incoming.Values)
        {
            context.ChatCursors.Add(Copy(added));
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static ChatCursor Copy(ChatCursor cursor) => new()
    {
        Id = cursor.Id, SourceAccountId = cursor.SourceAccountId, CursorKind = cursor.CursorKind, ConversationId = cursor.ConversationId,
        ThreadTs = cursor.ThreadTs, ConversationLabel = cursor.ConversationLabel, LastTs = cursor.LastTs,
        LastActivityUtc = cursor.LastActivityUtc, LastPolledUtc = cursor.LastPolledUtc, FollowUntilUtc = cursor.FollowUntilUtc,
    };
}
