// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Deletes every entry and the vault row in one transaction. The next use creates a new vault with a new vault id; paired devices stay.
/// </summary>
/// <param name="vaults">Deletes the vault</param>
public sealed class DeleteVaultCommandHandler(IChannelVaultRepository vaults) : IRequestHandler<DeleteVaultCommand>
{
    public async Task<Unit> Handle(DeleteVaultCommand request, CancellationToken cancellationToken)
    {
        await vaults.ResetAsync(cancellationToken);
        return Unit.Value;
    }
}
