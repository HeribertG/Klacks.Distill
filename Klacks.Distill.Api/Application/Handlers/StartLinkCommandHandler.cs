// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts a new link through <see cref="LinkedDeviceLinking"/>.
/// </summary>
/// <param name="linking">The link flow</param>
public sealed class StartLinkCommandHandler(LinkedDeviceLinking linking) : IRequestHandler<StartLinkCommand, StartLinkOutcome>
{
    public Task<StartLinkOutcome> Handle(StartLinkCommand request, CancellationToken cancellationToken) =>
        linking.StartAsync(request.Input, cancellationToken);
}
