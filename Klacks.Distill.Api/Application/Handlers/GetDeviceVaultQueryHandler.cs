// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reads the vault for a paired browser. The vault row is created on the first read, so the extension always gets a vault id, also
/// before a vault password was set. The answer carries what the server stores and nothing it could read: the key-derivation parameters,
/// the wrapped key and every entry (reserved ones included, oldest first) as ciphertext.
/// </summary>
/// <param name="vaults">Reads the vault row and the entries</param>
/// <param name="time">Names the creation time of a new vault row</param>
public sealed class GetDeviceVaultQueryHandler(IChannelVaultRepository vaults, TimeProvider time)
    : IRequestHandler<GetDeviceVaultQuery, DeviceVaultView>
{
    public async Task<DeviceVaultView> Handle(GetDeviceVaultQuery request, CancellationToken cancellationToken)
    {
        var vault = await vaults.EnsureAsync(time.GetUtcNow().UtcDateTime, cancellationToken);
        var entries = await vaults.ListEntriesAsync(cancellationToken);
        return new DeviceVaultView(
            vault.VaultId,
            vault.IsInitialized,
            vault.KeyVersion,
            VaultDefaults.KdfAlgorithm,
            vault.KdfIterations,
            vault.KdfSalt,
            vault.WrapIv,
            vault.WrappedKey,
            entries
                .Select(entry => new DeviceVaultEntry(entry.Id, entry.ServiceKey, entry.Version, entry.Iv, entry.Ciphertext, entry.UpdatedUtc))
                .ToList());
    }
}
