// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes one approved private destination. New connections to it are refused from then on: the row is deleted, the held list is
/// replaced, and the sign-in log gets a row, which also notifies the owner.
/// </summary>
/// <param name="repository">The stored entries</param>
/// <param name="approvals">The held list the connect guard reads</param>
/// <param name="deployment">The deployment mode; the list is changed in the internet mode only</param>
/// <param name="events">Writes the sign-in log</param>
public sealed class DeletePrivateDestinationCommandHandler(
    IApprovedPrivateDestinationRepository repository,
    ApprovedPrivateDestinations approvals,
    IOptions<DeploymentOptions> deployment,
    SignInEventRecorder events)
    : IRequestHandler<DeletePrivateDestinationCommand, PrivateDestinationWriteResult>
{
    public async Task<PrivateDestinationWriteResult> Handle(DeletePrivateDestinationCommand request, CancellationToken cancellationToken)
    {
        if (!deployment.Value.IsInternet)
        {
            return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.NotAvailableInLocalMode);
        }

        if (!await repository.DeleteAsync(request.Id, cancellationToken))
        {
            return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.NotFound);
        }

        await approvals.ReloadAsync(repository.ListAsync, CancellationToken.None);
        await events.RecordAsync(
            SignInEventKind.PrivateDestinationsChanged, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        return new PrivateDestinationWriteResult(PrivateDestinationWriteOutcome.Saved);
    }
}
