// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The distilled notes. The list shows one page in a state tab (open by default), most important first unless sorted by time, with
/// filters for importance, kind, account, deadline, received time and a text search; the counts give the size of each tab under the
/// same filters, up to the list time they answer with, and a digest of the Open and of the Stepped-back set. The owner sets and clears "done" (PUT/DELETE …/done) and "kept open" (PUT/DELETE …/kept-open) per note, keyed by its
/// message reference id: 204, also when nothing changed (the first time stays); 404 when there is no such note. POST /api/notes/done
/// marks done every note of the Open or Stepped-back tab under the filters that was created up to the list time sent back, when
/// exactly the shown set still matches (its count and the digest of the tab from the same counts answer): 200 with the number, 409 when
/// the list changed, 400 for another tab, a count out of range, a missing or invalid list time or a missing or malformed digest.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/notes")]
public sealed class NotesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<PagedList<NoteListItem>> List([FromQuery] NoteListFilter filter, CancellationToken cancellationToken) =>
        mediator.Send(new ListNotesQuery(filter), cancellationToken);

    [HttpGet("counts")]
    public Task<NoteStateCounts> Counts([FromQuery] NoteSelection filter, CancellationToken cancellationToken) =>
        mediator.Send(new CountNotesByStateQuery(filter), cancellationToken);

    [HttpPost("done")]
    public async Task<ActionResult<MarkShownNotesDoneAnswer>> MarkShownDone(
        [FromBody] MarkShownNotesDoneInput input, CancellationToken cancellationToken)
    {
        var filter = input.Filter!;
        if (!ListedInstant.TryParseUtc(input.ListedAtUtc, out var listedAtUtc))
        {
            throw new ArgumentException("The list time passed validation but cannot be read.", nameof(input));
        }

        var outcome = await mediator.Send(
            new MarkShownNotesDoneCommand(filter, filter.State!.Value, input.Count!.Value, input.Digest!, listedAtUtc), cancellationToken);
        return outcome.Result switch
        {
            MarkShownNotesDoneResult.Marked => Ok(new MarkShownNotesDoneAnswer(outcome.Marked)),
            MarkShownNotesDoneResult.CountChanged => Conflict(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }

    [HttpPut("{messageRefId:guid}/done")]
    public Task<IActionResult> MarkDone(Guid messageRefId, CancellationToken cancellationToken) =>
        ChangeFactAsync(messageRefId, NoteFact.Done, true, cancellationToken);

    [HttpDelete("{messageRefId:guid}/done")]
    public Task<IActionResult> Reopen(Guid messageRefId, CancellationToken cancellationToken) =>
        ChangeFactAsync(messageRefId, NoteFact.Done, false, cancellationToken);

    [HttpPut("{messageRefId:guid}/kept-open")]
    public Task<IActionResult> KeepOpen(Guid messageRefId, CancellationToken cancellationToken) =>
        ChangeFactAsync(messageRefId, NoteFact.KeptOpen, true, cancellationToken);

    [HttpDelete("{messageRefId:guid}/kept-open")]
    public Task<IActionResult> ReleaseKeptOpen(Guid messageRefId, CancellationToken cancellationToken) =>
        ChangeFactAsync(messageRefId, NoteFact.KeptOpen, false, cancellationToken);

    private async Task<IActionResult> ChangeFactAsync(Guid messageRefId, NoteFact fact, bool set, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetNoteFactCommand(messageRefId, fact, set), cancellationToken);
        return result switch
        {
            NoteFactResult.Changed => NoContent(),
            NoteFactResult.UnknownNote => NotFound(),
            _ => throw new ArgumentOutOfRangeException(nameof(fact), result, null),
        };
    }
}
