// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The second factor on the owner of an <see cref="InMemoryOwnerAccountRepository"/>, with the same conditional rules as the database:
/// a step is accepted only after the last one, a recovery code is used once.
/// </summary>
/// <param name="owners">Holds the owner row and its recovery codes</param>
/// <param name="sessions">The sessions an enable or disable revokes</param>
internal sealed class InMemoryOwnerSecondFactorRepository(InMemoryOwnerAccountRepository owners, InMemoryOwnerSessionRepository sessions)
    : IOwnerSecondFactorRepository
{
    public Task<bool> TryAcceptTotpStepAsync(long step, CancellationToken cancellationToken)
    {
        var owner = owners.Owner;
        if (owner?.TotpEnrolledUtc is null || (owner.TotpLastStep is { } last && last >= step))
        {
            return Task.FromResult(false);
        }

        owner.TotpLastStep = step;
        return Task.FromResult(true);
    }

    public Task<bool> EnableTotpAsync(
        string protectedSecret,
        long confirmedStep,
        DateTime enrolledUtc,
        IReadOnlyList<OwnerRecoveryCode> recoveryCodes,
        Guid keptSessionId,
        CancellationToken cancellationToken)
    {
        if (owners.Owner is not { } owner)
        {
            return Task.FromResult(false);
        }

        owner.ProtectedTotpSecret = protectedSecret;
        owner.TotpLastStep = confirmedStep;
        owner.TotpEnrolledUtc = enrolledUtc;
        owners.RecoveryCodes.Clear();
        owners.RecoveryCodes.AddRange(recoveryCodes);
        RevokeOthers(enrolledUtc, keptSessionId);
        foreach (var kept in sessions.Rows.Where(row => row.Id == keptSessionId))
        {
            kept.AuthMethod = OwnerAuthMethod.PasswordTotp;
        }

        return Task.FromResult(true);
    }

    public Task<bool> DisableTotpAsync(DateTime disabledUtc, Guid keptSessionId, CancellationToken cancellationToken)
    {
        if (owners.Owner is not { TotpEnrolledUtc: not null } owner)
        {
            return Task.FromResult(false);
        }

        owner.ProtectedTotpSecret = null;
        owner.TotpLastStep = null;
        owner.TotpEnrolledUtc = null;
        owners.RecoveryCodes.Clear();
        RevokeOthers(disabledUtc, keptSessionId);
        return Task.FromResult(true);
    }

    public Task<bool> ReplaceRecoveryCodesAsync(
        IReadOnlyList<OwnerRecoveryCode> recoveryCodes, bool requireTotp, CancellationToken cancellationToken)
    {
        if (owners.Owner is null || (requireTotp && owners.Owner.TotpEnrolledUtc is null))
        {
            return Task.FromResult(false);
        }

        owners.RecoveryCodes.Clear();
        owners.RecoveryCodes.AddRange(recoveryCodes);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<OwnerRecoveryCode>> ListUnusedRecoveryCodesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OwnerRecoveryCode>>(owners.RecoveryCodes.Where(code => code.UsedUtc is null).ToList());

    public Task<bool> TryUseRecoveryCodeAsync(Guid id, DateTime usedUtc, CancellationToken cancellationToken)
    {
        var code = owners.RecoveryCodes.SingleOrDefault(row => row.Id == id && row.UsedUtc is null);
        if (code is null)
        {
            return Task.FromResult(false);
        }

        code.UsedUtc = usedUtc;
        return Task.FromResult(true);
    }

    private void RevokeOthers(DateTime revokedUtc, Guid keptSessionId)
    {
        foreach (var session in sessions.Rows.Where(session => session.Id != keptSessionId && session.RevokedUtc is null))
        {
            session.RevokedUtc = revokedUtc;
        }
    }
}
