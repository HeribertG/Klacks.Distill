// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// Source accounts: create, list, change the password of a password mailbox, test the connection and delete. Secrets are accepted on
/// create and on a password change and never returned. A create for a mailbox that already has an account answers 422 without a detail;
/// a password change answers 204, 404 (unknown account), 409 (a Microsoft account, whose secret is a sign-in) or 400.
/// Deleting removes only the own rows of Distill (account, message references, notes); nothing happens on the mail server or in Slack:
/// 204 or 404. A Telegram account first ends Distill's own Telegram session (best effort) and its 204 carries the header
/// <c>X-Distill-Remote-Logout: done | failed</c> (<see cref="RemoteLogoutHeaders"/>); the rows are removed in both cases. A Telegram
/// account answers 409 on the password route and on the processing mode Distill. The connection test answers 200 with the result kind;
/// after three rejected passwords of a mailbox that kind is SignInHalted and the provider is not contacted again until the owner
/// releases exactly one more try with POST …/sign-in-halt/release: 204, 404 (unknown account), 409 (the mailbox is not halted).
/// The connection settings of a password mailbox (server, port, encryption, user name and optionally a new password) are changed with
/// PUT …/connection: the new settings are tested first and stored only when the test connected; 200 with whether they were stored and
/// the test result, 404 (unknown account), 409 (not a password mailbox), 422 (another account already reads that mailbox), 400 (a
/// Microsoft mail server, a changed server without a new password, or a malformed body); it needs an unrestricted session.
/// A create, password or connection body over <see cref="SecretRequestLimits.MaxBodyBytes"/> is refused with 413 before it is read.
/// The processing mode of a chat account is set with PUT …/processing-mode: 204, 404, 409 (a mail account, or Distill for a kind
/// without AI), 400. The display name of an account of any kind is set with PUT …/display-name: 204, 404, 400 (empty after cleaning,
/// over the name limit, malformed). The icon is set or cleared with PUT …/icon: 204, 404, 400 (an unknown key, or a body without the
/// <c>iconKey</c> property; an explicit null clears the icon). Whether read notes step back is switched with PUT …/step-back-when-read:
/// 204, 404, 400 (a body without <c>enabled</c>, with null or another type); a session restricted to the recovery way gets 403.
/// Whether answered notes step back is switched the same way with PUT …/step-back-when-answered (same answers).
/// The owner's "do not ask again" for the open links in Outlook of a Microsoft mailbox is set with PUT …/open-links-declined: 204,
/// 404, 409 (not a Microsoft mailbox), 400 (a body without <c>declined</c>, with null or another type); a recovery session gets 403.
/// A body of these six settings routes over <see cref="SourceAccountRequestLimits.SettingsBodyBytes"/> is refused with 413 before
/// it is read.
/// </summary>
/// <param name="mediator">Dispatches commands and queries</param>
/// <param name="recorder">Reports to the run of a setup playbook</param>
[ApiController]
[Route("api/source-accounts")]
public sealed class SourceAccountsController(IMediator mediator, ISetupPlaybookRecorder recorder) : ControllerBase
{
    [HttpGet]
    public Task<List<SourceAccountSummary>> List(CancellationToken cancellationToken) =>
        mediator.Send(new ListSourceAccountsQuery(), cancellationToken);

    [HttpPost]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<ActionResult<Guid>> Create([FromBody] SourceAccountInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new CreateSourceAccountCommand(input), cancellationToken);
        if (outcome.Result == CreateSourceAccountResult.Created)
        {
            recorder.MailboxSaved(outcome.AccountId!.Value);
        }

        return outcome.Result switch
        {
            CreateSourceAccountResult.Created => Ok(outcome.AccountId),
            CreateSourceAccountResult.AlreadyExists => UnprocessableEntity(),
            CreateSourceAccountResult.InvalidName => BadRequest(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("{id:guid}/password")]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<IActionResult> ChangePassword(Guid id, [FromBody] SourceAccountPasswordInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ChangeSourceAccountPasswordCommand(id, input.Password), cancellationToken);
        return result switch
        {
            ChangeSourceAccountPasswordResult.Changed => NoContent(),
            ChangeSourceAccountPasswordResult.UnknownAccount => NotFound(),
            ChangeSourceAccountPasswordResult.NotPasswordAccount => Conflict(),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, null),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("{id:guid}/connection")]
    [RequestSizeLimit(SecretRequestLimits.MaxBodyBytes)]
    public async Task<ActionResult<MailboxConnectionChange>> ChangeConnection(
        Guid id, [FromBody] MailboxConnectionInput input, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new ChangeMailboxConnectionCommand(id, input), cancellationToken);
        return outcome.Result switch
        {
            ChangeMailboxConnectionResult.Tested => Ok(outcome.Change),
            ChangeMailboxConnectionResult.UnknownAccount => NotFound(),
            ChangeMailboxConnectionResult.NotPasswordAccount => Conflict(),
            ChangeMailboxConnectionResult.AlreadyExists => UnprocessableEntity(),
            ChangeMailboxConnectionResult.MicrosoftHost => BadRequest(),
            ChangeMailboxConnectionResult.PasswordRequired => BadRequest(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), outcome.Result, null),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("{id:guid}/processing-mode")]
    [RequestSizeLimit(SourceAccountRequestLimits.SettingsBodyBytes)]
    public async Task<IActionResult> SetProcessingMode(Guid id, [FromBody] ProcessingModeInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetProcessingModeCommand(id, input.Mode!.Value, input.NotifyPreviewEnabled, input.IncludeBotMessages), cancellationToken);
        return result switch
        {
            SetProcessingModeResult.Changed => NoContent(),
            SetProcessingModeResult.UnknownAccount => NotFound(),
            SetProcessingModeResult.NotAllowed => Conflict(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), result, null),
        };
    }

    [HttpPut("{id:guid}/display-name")]
    [RequestSizeLimit(SourceAccountRequestLimits.SettingsBodyBytes)]
    public async Task<IActionResult> Rename(Guid id, [FromBody] AccountDisplayNameInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RenameSourceAccountCommand(id, input.DisplayName), cancellationToken);
        return result switch
        {
            RenameSourceAccountResult.Renamed => NoContent(),
            RenameSourceAccountResult.UnknownAccount => NotFound(),
            RenameSourceAccountResult.InvalidName => BadRequest(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), result, null),
        };
    }

    [HttpPut("{id:guid}/icon")]
    [RequestSizeLimit(SourceAccountRequestLimits.SettingsBodyBytes)]
    public async Task<IActionResult> SetIcon(Guid id, [FromBody] AccountIconInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetAccountIconCommand(id, input.IconKey), cancellationToken);
        return result switch
        {
            SetAccountIconResult.Changed => NoContent(),
            SetAccountIconResult.UnknownAccount => NotFound(),
            SetAccountIconResult.UnknownIcon => BadRequest(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), result, null),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("{id:guid}/step-back-when-read")]
    [RequestSizeLimit(SourceAccountRequestLimits.SettingsBodyBytes)]
    public async Task<IActionResult> SetStepBackWhenRead(Guid id, [FromBody] StepBackWhenReadInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetStepBackWhenReadCommand(id, input.Enabled!.Value), cancellationToken);
        return result switch
        {
            SetStepBackWhenReadResult.Changed => NoContent(),
            SetStepBackWhenReadResult.UnknownAccount => NotFound(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), result, null),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("{id:guid}/step-back-when-answered")]
    [RequestSizeLimit(SourceAccountRequestLimits.SettingsBodyBytes)]
    public async Task<IActionResult> SetStepBackWhenAnswered(
        Guid id, [FromBody] StepBackWhenAnsweredInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetStepBackWhenAnsweredCommand(id, input.Enabled!.Value), cancellationToken);
        return result switch
        {
            SetStepBackWhenAnsweredResult.Changed => NoContent(),
            SetStepBackWhenAnsweredResult.UnknownAccount => NotFound(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), result, null),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpPut("{id:guid}/open-links-declined")]
    [RequestSizeLimit(SourceAccountRequestLimits.SettingsBodyBytes)]
    public async Task<IActionResult> SetOpenLinksDeclined(Guid id, [FromBody] OpenLinksDeclinedInput input, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetOpenLinksDeclinedCommand(id, input.Declined!.Value), cancellationToken);
        return result switch
        {
            SetOpenLinksDeclinedResult.Changed => NoContent(),
            SetOpenLinksDeclinedResult.UnknownAccount => NotFound(),
            SetOpenLinksDeclinedResult.NotMicrosoftMailbox => Conflict(),
            _ => throw new ArgumentOutOfRangeException(nameof(input), result, null),
        };
    }

    [HttpPost("{id:guid}/test")]
    public async Task<ActionResult<SourceConnectionTestResult>> TestConnection(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new TestSourceAccountConnectionCommand(id), cancellationToken);
        if (result is null)
        {
            return NotFound();
        }

        recorder.ConnectionTested(id, result);
        return Ok(result);
    }

    [HttpPost("{id:guid}/sign-in-halt/release")]
    public async Task<IActionResult> ReleaseSignInHalt(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ReleaseSignInHaltCommand(id), cancellationToken);
        if (result == ReleaseSignInHaltResult.Released)
        {
            recorder.HaltReleased(id);
        }

        return result switch
        {
            ReleaseSignInHaltResult.Released => NoContent(),
            ReleaseSignInHaltResult.UnknownAccount => NotFound(),
            ReleaseSignInHaltResult.NotHalted => Conflict(),
            _ => throw new ArgumentOutOfRangeException(nameof(id), result, null),
        };
    }

    [Authorize(Policy = UnrestrictedSessionRequirement.SessionPolicyName)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new DeleteSourceAccountCommand(id), cancellationToken);
        if (!outcome.Removed)
        {
            return NotFound();
        }

        recorder.AccountRemoved(id);
        if (outcome.RemoteLogout != RemoteLogoutResult.NotNeeded)
        {
            Response.Headers[RemoteLogoutHeaders.HeaderName] =
                outcome.RemoteLogout == RemoteLogoutResult.Done ? RemoteLogoutHeaders.Done : RemoteLogoutHeaders.Failed;
        }

        return NoContent();
    }
}
