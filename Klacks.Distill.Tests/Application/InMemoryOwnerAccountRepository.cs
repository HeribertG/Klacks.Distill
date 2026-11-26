// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

internal sealed class InMemoryOwnerAccountRepository : IOwnerAccountRepository
{
    internal OwnerAccount? Owner { get; set; }

    internal int RehashCount { get; private set; }

    internal Action? BeforeRehash { get; set; }

    public Task<OwnerAccount?> FindAsync(CancellationToken cancellationToken) => Task.FromResult(Copy(Owner));

    public Task<bool> TryAddAsync(OwnerAccount owner, CancellationToken cancellationToken)
    {
        if (Owner is not null)
        {
            return Task.FromResult(false);
        }

        Owner = Copy(owner);
        return Task.FromResult(true);
    }

    public Task<bool> SavePasswordAsync(string passwordHash, string securityStamp, DateTime changedUtc, CancellationToken cancellationToken)
    {
        if (Owner is null)
        {
            return Task.FromResult(false);
        }

        Owner.PasswordHash = passwordHash;
        Owner.SecurityStamp = securityStamp;
        Owner.PasswordChangedUtc = changedUtc;
        return Task.FromResult(true);
    }

    public Task<bool> SavePasswordHashAsync(string verifiedPasswordHash, string passwordHash, CancellationToken cancellationToken)
    {
        BeforeRehash?.Invoke();
        if (Owner is null || Owner.PasswordHash != verifiedPasswordHash)
        {
            return Task.FromResult(false);
        }

        Owner.PasswordHash = passwordHash;
        RehashCount++;
        return Task.FromResult(true);
    }

    public Task<bool> SaveSecurityStampAsync(string securityStamp, CancellationToken cancellationToken)
    {
        if (Owner is null)
        {
            return Task.FromResult(false);
        }

        Owner.SecurityStamp = securityStamp;
        return Task.FromResult(true);
    }

    private static OwnerAccount? Copy(OwnerAccount? owner) => owner is null ? null : new OwnerAccount
    {
        Id = owner.Id,
        PasswordHash = owner.PasswordHash,
        SecurityStamp = owner.SecurityStamp,
        CreatedUtc = owner.CreatedUtc,
        PasswordChangedUtc = owner.PasswordChangedUtc,
    };
}
