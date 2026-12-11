// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Vault;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Creates the pairing code: <see cref="VaultDefaults.PairingCodeLength"/> random characters, stored only as a keyed hash
/// (<see cref="VaultSecretGenerator.HashPairingCode(string)"/>) with an expiry of
/// <see cref="VaultDefaults.PairingCodeLifetimeMinutes"/> minutes; the code itself is in the answer once. A new code replaces the
/// waiting one.
/// </summary>
/// <param name="vaults">Stores the hash of the code</param>
/// <param name="time">Names the time of creation</param>
public sealed class CreateVaultPairingCodeCommandHandler(IChannelVaultRepository vaults, TimeProvider time)
    : IRequestHandler<CreateVaultPairingCodeCommand, VaultPairingCodeCreated>
{
    public async Task<VaultPairingCodeCreated> Handle(CreateVaultPairingCodeCommand request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var code = VaultSecretGenerator.NewPairingCode();
        var expires = now.AddMinutes(VaultDefaults.PairingCodeLifetimeMinutes);
        await vaults.SetPairingCodeAsync(VaultSecretGenerator.HashPairingCode(code), expires, now, cancellationToken);
        return new VaultPairingCodeCreated(VaultSecretGenerator.FormatPairingCode(code), expires);
    }
}
