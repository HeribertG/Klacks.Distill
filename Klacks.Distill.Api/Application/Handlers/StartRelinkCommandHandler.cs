// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts a re-link through <see cref="LinkedDeviceLinking"/>.
/// </summary>
/// <param name="linking">The link flow</param>
public sealed class StartRelinkCommandHandler(LinkedDeviceLinking linking) : IRequestHandler<StartRelinkCommand, StartLinkOutcome>
{
    public Task<StartLinkOutcome> Handle(StartRelinkCommand request, CancellationToken cancellationToken) =>
        linking.StartRelinkAsync(request.AccountId, request.Input, cancellationToken);
}
