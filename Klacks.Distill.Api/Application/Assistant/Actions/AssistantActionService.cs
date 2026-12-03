// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// The only holder of the executor: the action routes, the confirmation of a turn and the proposer run actions through it. A card runs
/// once: it is taken from the store before it runs, so a second confirm finds nothing. Topics are read by id from the notes the
/// assistant may see, never taken from the model.
/// </summary>
/// <param name="store">Holds the one open card</param>
/// <param name="executor">Writes the action and its audit entry</param>
/// <param name="notes">Gives the stored topics of the notes</param>
public sealed class AssistantActionService(
    IPendingAssistantActionStore store, AssistantActionExecutor executor, IAssistantReadRepository notes) : IAssistantActionService
{
    public async Task<AssistantActionExecution?> ConfirmAsync(
        Guid pendingId, AssistantActionOrigin origin, CancellationToken cancellationToken)
    {
        if (store.TryTake(pendingId) is not { } pending)
        {
            return null;
        }

        var result = await executor.ExecuteAsync(pending, origin, cancellationToken);
        return new AssistantActionExecution(result, await TopicsAsync(pending.TargetIds), pending.Id);
    }

    public bool Cancel(Guid pendingId) => store.Cancel(pendingId);

    public async Task<AssistantActionExecution> RunDirectAsync(
        PendingAssistantAction action, IReadOnlyList<AssistantActionNote> notes, CancellationToken cancellationToken) =>
        new(await executor.ExecuteAsync(action, AssistantActionOrigin.Direct, cancellationToken), notes, null);

    public async Task<AssistantActionExecution?> UndoAsync(Guid logId, CancellationToken cancellationToken)
    {
        var result = await executor.UndoAsync(logId, cancellationToken);
        return result is null ? null : new AssistantActionExecution(result, await TopicsAsync(result.ChangedIds), null);
    }

    private async Task<IReadOnlyList<AssistantActionNote>> TopicsAsync(IReadOnlyList<Guid> ids)
    {
        var found = new List<AssistantActionNote>(ids.Count);
        foreach (var id in ids)
        {
            if (await notes.FindNoteAsync(id, CancellationToken.None) is { } note)
            {
                found.Add(new AssistantActionNote(note.Id, note.Topic));
            }
        }

        return found;
    }
}
