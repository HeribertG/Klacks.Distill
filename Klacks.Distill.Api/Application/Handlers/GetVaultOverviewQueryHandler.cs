// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Builds the overview of the channel vault: whether a vault password was set, how many entries hold a stored login (version 1 or
/// higher) and every device, newest first. Without a vault row the overview is empty; the read never creates one.
/// </summary>
/// <param name="vaults">Reads the vault row and the entries</param>
/// <param name="devices">Reads the paired devices</param>
public sealed class GetVaultOverviewQueryHandler(IChannelVaultRepository vaults, IVaultDeviceRepository devices)
    : IRequestHandler<GetVaultOverviewQuery, VaultOverview>
{
    public async Task<VaultOverview> Handle(GetVaultOverviewQuery request, CancellationToken cancellationToken)
    {
        var vault = await vaults.FindAsync(cancellationToken);
        var entries = vault is null ? [] : await vaults.ListEntriesAsync(cancellationToken);
        var listed = await devices.ListAsync(cancellationToken);
        return new VaultOverview(
            vault?.IsInitialized ?? false,
            entries.Count(entry => entry.Version > 0),
            listed.Select(device => new VaultDeviceSummary(device.Id, device.Name, device.CreatedUtc, device.LastUsedUtc, device.RevokedUtc)).ToList());
    }
}
