// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

internal sealed class InMemoryOwnerAccountRepository(InMemoryOwnerSessionRepository sessions) : IOwnerAccountRepository
{
    internal OwnerAccount? Owner { get; set; }

    internal List<OwnerRecoveryCode> RecoveryCodes { get; } = [];

    internal OwnerPasskey? FirstPasskey { get; private set; }

    internal int RehashCount { get; private set; }

    internal Action? BeforeRehash { get; set; }

    public Task<OwnerAccount?> FindAsync(CancellationToken cancellationToken) => Task.FromResult(Copy(Owner));

    public Task<bool> TryAddAsync(OwnerAccount owner, CancellationToken cancellationToken) => TryAddAsync(owner, [], null, cancellationToken);

    public Task<bool> TryAddAsync(
        OwnerAccount owner, IReadOnlyList<OwnerRecoveryCode> recoveryCodes, OwnerPasskey? firstPasskey, CancellationToken cancellationToken)
    {
        if (Owner is not null)
        {
            return Task.FromResult(false);
        }

        Owner = Copy(owner);
        RecoveryCodes.AddRange(recoveryCodes);
        FirstPasskey = firstPasskey;
        return Task.FromResult(true);
    }

    public Task<bool> SavePasswordAsync(string passwordHash, DateTime changedUtc, Guid keptSessionId, CancellationToken cancellationToken)
    {
        if (Owner is null)
        {
            return Task.FromResult(false);
        }

        Owner.PasswordHash = passwordHash;
        Owner.PasswordChangedUtc = changedUtc;
        foreach (var session in sessions.Rows.Where(session => session.Id != keptSessionId && session.RevokedUtc is null))
        {
            session.RevokedUtc = changedUtc;
        }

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

    private static OwnerAccount? Copy(OwnerAccount? owner) => owner is null ? null : new OwnerAccount
    {
        Id = owner.Id,
        PasswordHash = owner.PasswordHash,
        CreatedUtc = owner.CreatedUtc,
        PasswordChangedUtc = owner.PasswordChangedUtc,
        ProtectedTotpSecret = owner.ProtectedTotpSecret,
        TotpLastStep = owner.TotpLastStep,
        TotpEnrolledUtc = owner.TotpEnrolledUtc,
    };
}
