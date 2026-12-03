// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Drops the pairing in progress, if any.
/// </summary>
/// <param name="pairings">Holds the pairing</param>
public sealed class CancelBotPairingCommandHandler(IPendingBotPairingStore pairings) : IRequestHandler<CancelBotPairingCommand, Unit>
{
    public Task<Unit> Handle(CancelBotPairingCommand request, CancellationToken cancellationToken)
    {
        pairings.Clear();
        return Unit.Task;
    }
}
