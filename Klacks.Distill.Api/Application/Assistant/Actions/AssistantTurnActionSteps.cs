// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// What a turn does with actions. Before any model: an owner message that is a confirmation word and names the open card runs it.
/// Any other message cancels the open card when its turn starts (a turn refused before the stream leaves the card open). During
/// the rounds: the results of direct actions become action_result events, and a proposal stops the turn, whose answer then ends
/// with Distill's card line. At the end: the proposal is announced only when the turn was stored, otherwise (failure or client
/// gone) it is cancelled.
/// </summary>
/// <param name="store">Holds the one open card</param>
/// <param name="actions">Runs a confirmed card</param>
/// <param name="turn">What the action skills did in this turn</param>
public sealed class AssistantTurnActionSteps(IPendingAssistantActionStore store, IAssistantActionService actions, AssistantActionTurnState turn)
{
    public bool ProposalMade => turn.Proposal is not null;

    public void Begin() => turn.Reset();

    public async Task<AssistantActionExecution?> TryConfirmAsync(AssistantTurnRequest request, CancellationToken cancellationToken)
    {
        var open = store.Current();
        if (open is null || request.ConfirmsPendingId != open.Id || !AssistantConfirmationMatcher.IsConfirmation(request.Message))
        {
            return null;
        }

        return await actions.ConfirmAsync(open.Id, AssistantActionOrigin.ConfirmMessage, cancellationToken);
    }

    public Guid? CancelOpen() => store.Current() is { } open && actions.Cancel(open.Id) ? open.Id : null;

    public IEnumerable<AssistantStreamEvent> TakeExecutedEvents() => turn.TakeExecuted().Select(AssistantStreamEvent.ActionResult);

    public string WithCardLine(string shown, string? language)
    {
        var cardLine = AssistantActionTexts.In(AssistantActionTexts.Proposed, language);
        return shown.Length == 0 ? cardLine : shown + AssistantSystemPrompt.RoundSeparator + cardLine;
    }

    public AssistantStreamEvent? Finish(bool stored)
    {
        if (turn.Proposal is not { } proposal)
        {
            return null;
        }

        if (stored)
        {
            return AssistantStreamEvent.ActionProposed(proposal);
        }

        actions.Cancel(proposal.Pending.Id);
        return null;
    }

    public void Abandon()
    {
        if (turn.Proposal is { } proposal)
        {
            actions.Cancel(proposal.Pending.Id);
        }
    }

    public static string ConfirmationLine(AssistantActionOutcome outcome, string? language) => AssistantActionTexts.In(
        outcome is AssistantActionOutcome.Executed or AssistantActionOutcome.AlreadyRunning
            ? AssistantActionTexts.Executed
            : AssistantActionTexts.NotExecuted,
        language);
}
