// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The owner's side of the assistant's actions; none of them involves a model. <c>POST actions/{pendingId}/confirm</c> runs the open
/// card when it has that id (once: a second confirm finds no open card, 404 ActionNotOpen); <c>DELETE actions/{pendingId}</c> drops it
/// (204, also when it was no longer open); <c>POST actions/log/{logId}/undo</c> runs the inverse of an audit entry (404 ActionNotFound,
/// 409 NotUndoable or ChangedMeanwhile, 500 Failed); <c>GET actions</c> lists the audit of the retention time, newest first. Answers
/// carry codes, kinds, values of the fixed domain and the topics of the notes read by id, never an exception text. The guard header
/// and the session are checked before this code runs.
/// </summary>
/// <param name="mediator">Dispatches the audit query</param>
/// <param name="actions">The open card, the executor and the topics of notes</param>
[ApiController]
[Route("api/assistant/actions")]
public sealed class AssistantActionsController(IMediator mediator, AssistantTurnActions actions) : ControllerBase
{
    [HttpPost("{pendingId:guid}/confirm")]
    [NoFormValueProviders]
    public async Task<IActionResult> Confirm(Guid pendingId, CancellationToken cancellationToken)
    {
        var pending = actions.Store.TryTake(pendingId);
        if (pending is null)
        {
            return NotFound(new AssistantActionErrorAnswer(AssistantActionErrorCode.ActionNotOpen));
        }

        var result = await actions.Executor.ExecuteAsync(pending, AssistantActionOrigin.ConfirmIcon, cancellationToken);
        var notes = await actions.TopicsAsync(pending.TargetIds, cancellationToken);
        return result.Outcome == AssistantActionOutcome.Failed
            ? StatusCode(StatusCodes.Status500InternalServerError, new AssistantActionErrorAnswer(AssistantActionErrorCode.Failed))
            : Ok(AssistantActionAnswer.From(result, notes));
    }

    [HttpDelete("{pendingId:guid}")]
    public IActionResult Cancel(Guid pendingId)
    {
        actions.Store.Cancel(pendingId);
        return NoContent();
    }

    [HttpPost("log/{logId:guid}/undo")]
    [NoFormValueProviders]
    public async Task<IActionResult> Undo(Guid logId, CancellationToken cancellationToken)
    {
        var result = await actions.Executor.UndoAsync(logId, cancellationToken);
        if (result is null)
        {
            return NotFound(new AssistantActionErrorAnswer(AssistantActionErrorCode.ActionNotFound));
        }

        return result.Outcome switch
        {
            AssistantActionOutcome.Executed =>
                Ok(AssistantActionAnswer.From(result, await actions.TopicsAsync(result.ChangedIds, cancellationToken)) with { CanUndo = false }),
            AssistantActionOutcome.ChangedMeanwhile => Conflict(new AssistantActionErrorAnswer(AssistantActionErrorCode.ChangedMeanwhile)),
            AssistantActionOutcome.Refused => Conflict(new AssistantActionErrorAnswer(AssistantActionErrorCode.NotUndoable)),
            _ => StatusCode(StatusCodes.Status500InternalServerError, new AssistantActionErrorAnswer(AssistantActionErrorCode.Failed)),
        };
    }

    [HttpGet]
    public Task<IReadOnlyList<AssistantActionLogItem>> List(CancellationToken cancellationToken) =>
        mediator.Send(new ListAssistantActionsQuery(), cancellationToken);
}
