// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Cancels a link through <see cref="LinkedDeviceLinking"/>.
/// </summary>
/// <param name="linking">The link flow</param>
public sealed class CancelLinkCommandHandler(LinkedDeviceLinking linking) : IRequestHandler<CancelLinkCommand, bool>
{
    public Task<bool> Handle(CancelLinkCommand request, CancellationToken cancellationToken) => linking.CancelAsync(request.LinkId);
}
