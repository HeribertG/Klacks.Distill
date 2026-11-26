// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing: every write is saved immediately. <see cref="FindRefAsync"/> returns a tracked
/// entity; change it and call <see cref="SaveStateAsync"/> to persist the change, optionally with a note.
/// </summary>
public interface IMessageRepository
{
    Task<MessageRef?> FindRefAsync(Guid accountId, string externalId, CancellationToken cancellationToken);

    Task AddRefAsync(MessageRef messageRef, CancellationToken cancellationToken);

    Task SaveStateAsync(MessageRef messageRef, MessageNote? note, CancellationToken cancellationToken);

    Task<List<NoteListItem>> ListNotesAsync(int take, CancellationToken cancellationToken);
}
