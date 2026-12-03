// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The one way to run an assistant action: confirm the open card (by icon or by the owner's bound yes), cancel it, run a direct action
/// of a skill, or undo an audit entry. Each answer carries the result with the topics of its notes read by id.
/// </summary>
public interface IAssistantActionService
{
    /// <summary>Takes the open card with this id and runs it; null when no such card is open (unknown, taken, cancelled, expired).</summary>
    Task<AssistantActionExecution?> ConfirmAsync(Guid pendingId, AssistantActionOrigin origin, CancellationToken cancellationToken);

    /// <summary>Drops the open card with this id; false when it was not open.</summary>
    bool Cancel(Guid pendingId);

    /// <summary>Runs an action of the direct class at once; the topics are the ones the skill already read. An action of the
    /// confirmation class is refused (Refused) and nothing is written.</summary>
    Task<AssistantActionExecution> RunDirectAsync(
        PendingAssistantAction action, IReadOnlyList<AssistantActionNote> notes, CancellationToken cancellationToken);

    /// <summary>Runs the inverse of an audit entry; null when the entry does not exist.</summary>
    Task<AssistantActionExecution?> UndoAsync(Guid logId, CancellationToken cancellationToken);
}
