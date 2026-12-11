// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The distilled notes. The list shows one page in a state tab (open by default), or with <c>focus</c> the page that holds that note, most important first unless sorted by time, with
/// filters for importance, kind, account, deadline, received time and a text search; the counts give the size of each tab under the
/// same filters, up to the list time they answer with, and a digest of the Open and of the Stepped-back set. The owner sets and clears "done" (PUT/DELETE …/done) and "kept open" (PUT/DELETE …/kept-open) per note, keyed by its
/// message reference id (DELETE …/done reopens and keeps a note read, moved or deleted in its source open; with ?undo=true it only clears
/// "done", the undo of a "done" just set): 204, also when nothing changed (the first time stays); 404 when there is no such note. POST /api/notes/done
/// marks done every note of the Open or Stepped-back tab under the filters that was created up to the list time sent back, when
/// exactly the shown set still matches (its count and the digest of the tab from the same counts answer): 200 with the number, 409 when
/// the list changed, 400 for another tab, a count out of range, a missing or invalid list time or a missing or malformed digest. And,
/// for one note, the address that opens its message in the original application, resolved at click time (POST …/open-link), and the
/// recheck of a mail note's state in its mailbox when the owner comes back after opening it (POST …/recheck).
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
[ApiController]
[Route("api/notes")]
public sealed class NotesController(IMediator mediator) : ControllerBase
{
    private const int MinRetryAfterSeconds = 1;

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
    public Task<IActionResult> Reopen(Guid messageRefId, [FromQuery] bool undo, CancellationToken cancellationToken) =>
        ChangeFactAsync(messageRefId, NoteFact.Done, false, cancellationToken, undo);

    [HttpPut("{messageRefId:guid}/kept-open")]
    public Task<IActionResult> KeepOpen(Guid messageRefId, CancellationToken cancellationToken) =>
        ChangeFactAsync(messageRefId, NoteFact.KeptOpen, true, cancellationToken);

    [HttpDelete("{messageRefId:guid}/kept-open")]
    public Task<IActionResult> ReleaseKeptOpen(Guid messageRefId, CancellationToken cancellationToken) =>
        ChangeFactAsync(messageRefId, NoteFact.KeptOpen, false, cancellationToken);

    /// <summary>
    /// Resolves, at the moment of the click, the address that opens the message of a note in its original application. No body.
    /// A direct link (Slack, Telegram, Gmail, a webmail start page) is answered as the list has it; for a Microsoft mail note Distill
    /// asks Microsoft Graph once for the web address of the mail with the stored Message-ID and answers it only when it is on an
    /// Outlook on the web host. The browser is never redirected by the server, and no answer but 200 carries an address. Every answer
    /// but 200 and 404 has the body <c>{ "kind": … }</c> (<see cref="MailOpenLinkRefusal"/>).
    /// </summary>
    /// <response code="200">Body <c>{ linkKind, url }</c>.</response>
    /// <response code="404">No such note (also a reference without a note, or one whose account was deleted). Problem details without detail.</response>
    /// <response code="409">Kind <c>Ambiguous</c>: two mails in the mailbox have this Message-ID.</response>
    /// <response code="410">Kind <c>MessageGone</c>: Microsoft found no mail with this Message-ID.</response>
    /// <response code="412">Kind <c>OpenLinksNotSetUp</c> or <c>OpenLinksNeedRenewal</c>.</response>
    /// <response code="422">Kind <c>NoOpenLink</c> (nothing can be offered for this mail) or <c>NotMailNote</c>.</response>
    /// <response code="424">Kind <c>MailboxNeedsSignIn</c>, <c>MicrosoftNotConfigured</c> or <c>MicrosoftAppRejected</c> (Microsoft rejected the application id; the mailbox's sign-in is untouched).</response>
    /// <response code="429">Kind <c>GraphThrottled</c>; header <c>Retry-After</c> (1 to 3600 seconds) when known.</response>
    /// <response code="502">Kind <c>MicrosoftUnavailable</c> or <c>MicrosoftAnswerRefused</c>.</response>
    [HttpPost("{messageRefId:guid}/open-link")]
    public async Task<IActionResult> ResolveOpenLink(Guid messageRefId, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new ResolveMailOpenLinkCommand(messageRefId), cancellationToken);
        return outcome.Result switch
        {
            ResolveMailOpenLinkResult.Resolved => Ok(new MailOpenLinkResolved(outcome.LinkKind!.Value, outcome.Url!)),
            ResolveMailOpenLinkResult.NoteNotFound => NotFound(),
            ResolveMailOpenLinkResult.Refused => Refused(outcome.Refusal!.Value, outcome.RetryAfterSeconds),
            _ => throw new ArgumentOutOfRangeException(nameof(messageRefId), outcome.Result, null),
        };
    }

    /// <summary>
    /// Asks the mailbox of one mail note again, right away and read-only, whether its mail was read, answered, moved or deleted there,
    /// stores the answer as a pass would, and answers the note as the list shows it (the UI calls this when the owner comes back to
    /// Distill after opening the mail). No body. A note the mailbox would not be asked about (done, account switched off or needing a
    /// new sign-in, both step-back switches off) and a mailbox that cannot be reached answer the stored note unchanged.
    /// </summary>
    /// <response code="200">The note, the same shape as one item of <c>GET /api/notes</c>.</response>
    /// <response code="404">No such note (also an expired one while the purge is on, or one whose account was deleted).</response>
    /// <response code="422">Kind <c>NotMailNote</c>: the note does not come from a mailbox.</response>
    /// <response code="429">This note was rechecked in the last seconds, or too many notes in the last minute, or its account is held after a refused login; header <c>Retry-After</c>.</response>
    [HttpPost("{messageRefId:guid}/recheck")]
    public async Task<IActionResult> Recheck(Guid messageRefId, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new RecheckNoteCommand(messageRefId), cancellationToken);
        switch (outcome.Result)
        {
            case RecheckNoteResult.Rechecked:
                return Ok(outcome.Note);
            case RecheckNoteResult.NoteNotFound:
                return NotFound();
            case RecheckNoteResult.NotMailNote:
                return StatusCode(StatusCodes.Status422UnprocessableEntity, new MailOpenLinkRefused(MailOpenLinkRefusal.NotMailNote));
            case RecheckNoteResult.RateLimited:
                Response.Headers.RetryAfter = outcome.RetryAfterSeconds!.Value.ToString(CultureInfo.InvariantCulture);
                return StatusCode(StatusCodes.Status429TooManyRequests);
            default:
                throw new ArgumentOutOfRangeException(nameof(messageRefId), outcome.Result, null);
        }
    }

    private ObjectResult Refused(MailOpenLinkRefusal refusal, int? retryAfterSeconds)
    {
        var status = refusal switch
        {
            MailOpenLinkRefusal.MessageGone => StatusCodes.Status410Gone,
            MailOpenLinkRefusal.Ambiguous => StatusCodes.Status409Conflict,
            MailOpenLinkRefusal.OpenLinksNotSetUp or MailOpenLinkRefusal.OpenLinksNeedRenewal => StatusCodes.Status412PreconditionFailed,
            MailOpenLinkRefusal.MailboxNeedsSignIn or MailOpenLinkRefusal.MicrosoftNotConfigured or MailOpenLinkRefusal.MicrosoftAppRejected =>
                StatusCodes.Status424FailedDependency,
            MailOpenLinkRefusal.NoOpenLink or MailOpenLinkRefusal.NotMailNote => StatusCodes.Status422UnprocessableEntity,
            MailOpenLinkRefusal.GraphThrottled => StatusCodes.Status429TooManyRequests,
            MailOpenLinkRefusal.MicrosoftUnavailable or MailOpenLinkRefusal.MicrosoftAnswerRefused => StatusCodes.Status502BadGateway,
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, null),
        };
        if (refusal == MailOpenLinkRefusal.GraphThrottled && retryAfterSeconds is { } seconds)
        {
            Response.Headers.RetryAfter = Math.Clamp(seconds, MinRetryAfterSeconds, MailOpenLinkDefaults.MaxRetryAfterSeconds)
                .ToString(CultureInfo.InvariantCulture);
        }

        return StatusCode(status, new MailOpenLinkRefused(refusal));
    }

    private async Task<IActionResult> ChangeFactAsync(
        Guid messageRefId, NoteFact fact, bool set, CancellationToken cancellationToken, bool undo = false)
    {
        var result = await mediator.Send(new SetNoteFactCommand(messageRefId, fact, set, undo), cancellationToken);
        return result switch
        {
            NoteFactResult.Changed => NoContent(),
            NoteFactResult.UnknownNote => NotFound(),
            _ => throw new ArgumentOutOfRangeException(nameof(fact), result, null),
        };
    }
}
