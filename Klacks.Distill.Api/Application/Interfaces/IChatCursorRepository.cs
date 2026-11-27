// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing store of the chat cursors of one account. <see cref="ListAsync"/> hands out untracked copies; the reader changes
/// them and the pass writes the whole set back with <see cref="ReplaceAsync"/>, after the references of the messages they move past
/// were stored.
/// </summary>
public interface IChatCursorRepository
{
    Task<List<ChatCursor>> ListAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Makes the stored cursors of the account exactly the given set in one save: a cursor with a known id is updated, a new one is
    /// inserted, a stored one that is not in the set is removed.
    /// </summary>
    /// <param name="accountId">The account whose cursors are replaced</param>
    /// <param name="cursors">The complete new set; every cursor must belong to the account</param>
    /// <param name="cancellationToken">Cancels the save</param>
    Task ReplaceAsync(Guid accountId, IReadOnlyList<ChatCursor> cursors, CancellationToken cancellationToken);
}
