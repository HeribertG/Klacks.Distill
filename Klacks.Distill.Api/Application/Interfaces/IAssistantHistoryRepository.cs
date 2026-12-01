// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The assistant's running thread. Every call commits at once. A read never returns a message older than the retention time, also
/// before the daily sweep has deleted it.
/// </summary>
public interface IAssistantHistoryRepository
{
    /// <summary>
    /// Stores the messages together or not at all.
    /// </summary>
    Task AddAsync(IReadOnlyList<AssistantMessage> messages, CancellationToken cancellationToken);

    /// <summary>
    /// The newest <paramref name="take"/> messages within the retention time, oldest first.
    /// </summary>
    /// <param name="take">The most messages to return</param>
    Task<IReadOnlyList<AssistantMessage>> ListAsync(int take, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the messages whose retention time is over; returns how many.
    /// </summary>
    Task<int> DeleteExpiredAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Deletes every message; returns how many.
    /// </summary>
    Task<int> DeleteAllAsync(CancellationToken cancellationToken);
}
