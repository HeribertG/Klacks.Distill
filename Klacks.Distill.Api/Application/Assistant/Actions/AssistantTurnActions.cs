// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// What a turn needs of the actions: the open card, the executor of a confirmation by message, what the action skills did in the
/// turn, and the topics of a card's notes read by id from the notes the assistant may see.
/// </summary>
/// <param name="store">Holds the one open proposal</param>
/// <param name="executor">Runs a confirmed proposal</param>
/// <param name="turn">What the action skills did in this turn</param>
/// <param name="notes">Gives the stored topics of the notes</param>
public sealed class AssistantTurnActions(
    IPendingAssistantActionStore store, AssistantActionExecutor executor, AssistantActionTurnState turn, IAssistantReadRepository notes)
{
    public IPendingAssistantActionStore Store => store;

    public AssistantActionExecutor Executor => executor;

    public AssistantActionTurnState Turn => turn;

    public async Task<IReadOnlyList<AssistantActionNote>> TopicsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        var found = new List<AssistantActionNote>(ids.Count);
        foreach (var id in ids)
        {
            if (await notes.FindNoteAsync(id, cancellationToken) is { } note)
            {
                found.Add(new AssistantActionNote(note.Id, note.Topic));
            }
        }

        return found;
    }
}
