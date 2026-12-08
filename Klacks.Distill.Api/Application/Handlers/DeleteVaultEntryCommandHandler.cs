// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Deletes a vault entry, reserved or stored. The service key is free again afterwards.
/// </summary>
/// <param name="vaults">Deletes the entry</param>
public sealed class DeleteVaultEntryCommandHandler(IChannelVaultRepository vaults) : IRequestHandler<DeleteVaultEntryCommand, bool>
{
    public Task<bool> Handle(DeleteVaultEntryCommand request, CancellationToken cancellationToken) =>
        vaults.DeleteEntryAsync(request.Id, cancellationToken);
}
