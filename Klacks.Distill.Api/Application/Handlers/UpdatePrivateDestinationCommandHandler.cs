// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Changes the port and the note of one approved private destination, under the same rules as a new entry. The change takes effect
/// at once: the row is written, the held list is replaced, and the sign-in log gets a row, which also notifies the owner.
/// </summary>
/// <param name="repository">The stored entries</param>
/// <param name="approvals">The held list the connect guard reads</param>
/// <param name="deployment">The deployment mode; the list is changed in the internet mode only</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="time">The clock</param>
public sealed class UpdatePrivateDestinationCommandHandler(
    IApprovedPrivateDestinationRepository repository,
    ApprovedPrivateDestinations approvals,
    IOptions<DeploymentOptions> deployment,
    SignInEventRecorder events,
    TimeProvider time)
    : IRequestHandler<UpdatePrivateDestinationCommand, PrivateDestinationWriteResult>
{
    public Task<PrivateDestinationWriteResult> Handle(UpdatePrivateDestinationCommand request, CancellationToken cancellationToken) =>
        deployment.Value.IsInternet
            ? approvals.ChangeAsync(() => UpdateAsync(request, cancellationToken), cancellationToken)
            : Task.FromResult(new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.NotAvailableInLocalMode));

    private async Task<PrivateDestinationWriteResult> UpdateAsync(UpdatePrivateDestinationCommand request, CancellationToken cancellationToken)
    {
        var existing = await repository.ListAsync(cancellationToken);
        approvals.Replace(existing);
        var entry = existing.FirstOrDefault(candidate => candidate.Id == request.Id);
        if (entry is null || !PrivateDestinationRule.TryParse(entry.Network, out var network))
        {
            return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.NotFound);
        }

        var refused = PrivateDestinationInputRule.Check(
            approvals.ClassOf(network), entry.Network, request.Input.Port, request.Input.Note, existing, entry.Id, out var note);
        if (refused is { } outcome)
        {
            return new PrivateDestinationWriteResult(outcome);
        }

        if (!await repository.UpdateAsync(entry.Id, request.Input.Port, note, time.GetUtcNow().UtcDateTime, CancellationToken.None))
        {
            return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.NotFound);
        }

        entry.Port = request.Input.Port;
        entry.Note = note;
        approvals.Replace(existing);
        await events.RecordAsync(
            SignInEventKind.PrivateDestinationsChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.Saved, PrivateDestinationSummaries.Of(entry));
    }
}
