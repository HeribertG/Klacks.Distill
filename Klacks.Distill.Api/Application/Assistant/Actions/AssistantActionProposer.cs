// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// Turns a checked action request into a proposal or, for the direct kinds and directions of <see cref="AssistantActionClassTable"/>,
/// into an action that runs at once through the action service. Each kind runs at most once per turn (a second valid call gets
/// OneActionPerTurn and nothing happens; a refused call does not use up the turn's one call of its kind). The value must fit the domain of its kind and every note must be one the assistant may see, otherwise the
/// whole call is refused (InvalidParameter, InvalidId) and nothing is proposed. A change of automatic reading or its interval while
/// the server configuration has switched automatic reading off is refused (SwitchedOffByServer): it would have no effect. A proposal stores the value before (for the card) and
/// the topics read by id, replaces an open proposal and ends the turn; the model is told only that the owner must confirm.
/// </summary>
/// <param name="store">Holds the one open proposal</param>
/// <param name="actions">Runs a direct action</param>
/// <param name="notes">Tells which notes the assistant may see and gives their topics</param>
/// <param name="current">Reads the value before of a setting</param>
/// <param name="turn">What the action skills did in this turn</param>
/// <param name="timeProvider">Names the expiry of a proposal</param>
public sealed class AssistantActionProposer(
    IPendingAssistantActionStore store,
    IAssistantActionService actions,
    IAssistantReadRepository notes,
    AssistantActionCurrentValues current,
    AssistantActionTurnState turn,
    TimeProvider timeProvider) : IAssistantActionProposer
{
    public async Task<SkillResult> ProposeAsync(AssistantActionRequest request, CancellationToken cancellationToken)
    {
        var isNoteKind = request.Kind is AssistantActionKind.NotesDone or AssistantActionKind.NotesKeptOpen;
        if (!AssistantActionValueRules.IsValid(request.Kind, request.Value)
            || request.TargetIds.Count > AssistantActionDefaults.MaxTargets
            || isNoteKind == (request.TargetIds.Count == 0))
        {
            return SkillResult.Failure(AssistantSkillErrors.InvalidParameter);
        }

        var cards = new List<AssistantActionNote>(request.TargetIds.Count);
        foreach (var id in request.TargetIds)
        {
            var note = await notes.FindNoteAsync(id, cancellationToken);
            if (note is null)
            {
                return SkillResult.Failure(AssistantSkillErrors.InvalidId);
            }

            cards.Add(new AssistantActionNote(note.Id, note.Topic));
        }

        if (await current.SwitchedOffByServerAsync(request.Kind, cancellationToken))
        {
            return SkillResult.Failure(AssistantSkillErrors.SwitchedOffByServer);
        }

        if (!turn.TryUse(request.Kind))
        {
            return SkillResult.Failure(AssistantSkillErrors.OneActionPerTurn);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (AssistantActionClassTable.Of(request.Kind, request.Value) == AssistantActionClass.Direct)
        {
            var action = new PendingAssistantAction(Guid.NewGuid(), request.Kind, request.TargetIds, request.Value, null, now);
            var execution = await actions.RunDirectAsync(action, cards, cancellationToken);
            turn.Ran(execution);
            return Answer(DirectStatus(execution.Result), request.Kind);
        }

        var before = isNoteKind
            ? AssistantActionValueRules.Flag(!AssistantActionValueRules.IsTrue(request.Value))
            : await current.ReadAsync(request.Kind, cancellationToken);
        var pending = new PendingAssistantAction(
            Guid.NewGuid(), request.Kind, request.TargetIds, request.Value, before,
            now.AddMinutes(AssistantActionDefaults.PendingExpiryMinutes));
        var replaced = store.Open(pending);
        turn.Proposed(new AssistantActionProposal(pending, cards, replaced));
        return Answer(AssistantActionResults.AwaitingOwnerConfirmation, request.Kind);
    }

    internal static string ActionName(AssistantActionKind kind) => kind switch
    {
        AssistantActionKind.FetchNow => AssistantActionResults.FetchNow,
        AssistantActionKind.NotesDone => AssistantActionResults.NotesDone,
        AssistantActionKind.NotesKeptOpen => AssistantActionResults.NotesKeptOpen,
        AssistantActionKind.DailyTokenLimit => AssistantActionResults.DailyTokenLimit,
        AssistantActionKind.NoteLanguage => AssistantActionResults.NoteLanguage,
        AssistantActionKind.SpokenReplies => AssistantActionResults.SpokenReplies,
        AssistantActionKind.ReplyVoice => AssistantActionResults.ReplyVoice,
        AssistantActionKind.AutomaticReading => AssistantActionResults.AutomaticReading,
        _ => AssistantActionResults.ReadingInterval,
    };

    private static SkillResult Answer(string status, AssistantActionKind kind) =>
        SkillResult.Ok(new AssistantActionSkillAnswer(status, ActionName(kind)), isDistillAuthored: true);

    private static string DirectStatus(AssistantActionResult result) => result.Outcome switch
    {
        AssistantActionOutcome.Executed when result.Kind == AssistantActionKind.FetchNow => AssistantActionResults.Started,
        AssistantActionOutcome.Executed => AssistantActionResults.Executed,
        AssistantActionOutcome.AlreadyRunning => AssistantActionResults.AlreadyRunning,
        AssistantActionOutcome.NothingToChange => AssistantActionResults.NothingToChange,
        AssistantActionOutcome.TargetGone => AssistantActionResults.TargetGone,
        AssistantActionOutcome.Refused => AssistantActionResults.Refused,
        _ => AssistantActionResults.Failed,
    };
}
