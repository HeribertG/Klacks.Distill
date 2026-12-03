// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// The only holder of the executor: the action routes, the confirmation of a turn and the proposer run actions through it. A card runs
/// once: it is taken from the store before it runs, so a second confirm finds nothing. A direct run of an action that the class table
/// puts in the confirmation class is refused and writes nothing. A confirm whose caller goes away while it waits for the one-at-a-time
/// lock ends as Cancelled: the card is gone and nothing ran. Topics are read by id from the notes the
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

        AssistantActionResult result;
        try
        {
            result = await executor.ExecuteAsync(pending, origin, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            result = new AssistantActionResult(null, pending.Kind, AssistantActionOutcome.Cancelled, [], pending.BeforeValue, pending.Value);
        }

        return new AssistantActionExecution(result, await TopicsAsync(pending.TargetIds), pending.Id);
    }

    public bool Cancel(Guid pendingId) => store.Cancel(pendingId);

    public async Task<AssistantActionExecution> RunDirectAsync(
        PendingAssistantAction action, IReadOnlyList<AssistantActionNote> notes, CancellationToken cancellationToken)
    {
        if (AssistantActionClassTable.Of(action.Kind, action.Value) != AssistantActionClass.Direct)
        {
            var refused = new AssistantActionResult(null, action.Kind, AssistantActionOutcome.Refused, [], null, action.Value);
            return new AssistantActionExecution(refused, notes, null);
        }

        return new(await executor.ExecuteAsync(action, AssistantActionOrigin.Direct, cancellationToken), notes, null);
    }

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
