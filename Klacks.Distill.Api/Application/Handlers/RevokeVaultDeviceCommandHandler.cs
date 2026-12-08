// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Revokes a paired browser extension at the current time. The row stays, so the list keeps its history; a revoked device is refused at
/// its next request.
/// </summary>
/// <param name="devices">Writes the revocation</param>
/// <param name="time">Names the time of the revocation</param>
public sealed class RevokeVaultDeviceCommandHandler(IVaultDeviceRepository devices, TimeProvider time)
    : IRequestHandler<RevokeVaultDeviceCommand, bool>
{
    public Task<bool> Handle(RevokeVaultDeviceCommand request, CancellationToken cancellationToken) =>
        devices.RevokeAsync(request.Id, time.GetUtcNow().UtcDateTime, cancellationToken);
}
