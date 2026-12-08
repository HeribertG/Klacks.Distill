// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Reserves a vault entry: the server assigns the id the extension needs before it can encrypt. A service key outside
/// <see cref="VaultServiceKeys.All"/> is refused, and so is a vault without a vault password. The reserved entry has version 0 and no
/// ciphertext; the repository refuses a second entry for the same key and an entry past <see cref="VaultDefaults.MaxEntries"/> in one
/// atomic step.
/// </summary>
/// <param name="vaults">Reads the vault row and adds the reserved entry</param>
/// <param name="time">Names the time of the reservation</param>
public sealed class ReserveVaultEntryCommandHandler(IChannelVaultRepository vaults, TimeProvider time)
    : IRequestHandler<ReserveVaultEntryCommand, ReserveVaultEntryOutcome>
{
    public async Task<ReserveVaultEntryOutcome> Handle(ReserveVaultEntryCommand request, CancellationToken cancellationToken)
    {
        var serviceKey = request.Input.ServiceKey;
        if (!VaultServiceKeys.IsKnown(serviceKey))
        {
            return Refused(ReserveVaultEntryResult.ServiceKeyInvalid);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var vault = await vaults.EnsureAsync(now, cancellationToken);
        if (!vault.IsInitialized)
        {
            return Refused(ReserveVaultEntryResult.VaultNotInitialized);
        }

        var entry = new VaultEntry { Id = Guid.NewGuid(), ServiceKey = serviceKey, CreatedUtc = now, UpdatedUtc = now };
        var result = await vaults.ReserveEntryAsync(entry, VaultDefaults.MaxEntries, cancellationToken);
        return result == ReserveVaultEntryResult.Reserved ? new ReserveVaultEntryOutcome(result, entry.Id) : Refused(result);
    }

    private static ReserveVaultEntryOutcome Refused(ReserveVaultEntryResult result) => new(result, null);
}
