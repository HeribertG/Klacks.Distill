// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing access to the second factor of the owner (login design §7.1): the authenticator columns of <c>owner_account</c> and
/// the rows of <c>owner_recovery_code</c>. Every use of a code is a conditional update, so a code or a time step is never accepted twice,
/// also not by two parallel requests.
/// </summary>
public interface IOwnerSecondFactorRepository
{
    /// <summary>
    /// Stores <paramref name="step"/> as the last accepted step, but only while an authenticator is set up and no step at or after it was
    /// accepted before.
    /// </summary>
    /// <returns>False when the step was used already (a replay or a parallel use), or no authenticator is set up</returns>
    Task<bool> TryAcceptTotpStepAsync(long step, CancellationToken cancellationToken);

    /// <summary>
    /// Sets up (or replaces) the authenticator in one transaction: the protected secret, its confirming step and the enrolment time, a new
    /// set of recovery codes in place of every earlier one, and the revocation of every other active session (login design §4.5).
    /// </summary>
    /// <param name="protectedSecret">The Base32 secret, encrypted with the key ring</param>
    /// <param name="confirmedStep">The step of the code that confirmed the set-up; it cannot be used again</param>
    /// <param name="enrolledUtc">The moment of the set-up, also the revocation time of the other sessions</param>
    /// <param name="recoveryCodes">The new recovery codes (hashes only)</param>
    /// <param name="keptSessionId">The session that made the change and stays signed in; its sign-in method becomes
    /// <see cref="Domain.Enums.OwnerAuthMethod.PasswordTotp"/>, so the exemption of a recovery-code session ends with the new
    /// authenticator</param>
    /// <returns>False, and nothing written, when no owner exists</returns>
    Task<bool> EnableTotpAsync(
        string protectedSecret,
        long confirmedStep,
        DateTime enrolledUtc,
        IReadOnlyList<OwnerRecoveryCode> recoveryCodes,
        Guid keptSessionId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Removes the authenticator and every recovery code in one transaction and revokes every other active session.
    /// </summary>
    /// <param name="disabledUtc">The moment, also the revocation time of the other sessions</param>
    /// <param name="keptSessionId">The session that made the change and stays signed in</param>
    /// <returns>False, and nothing written, when no authenticator is set up</returns>
    Task<bool> DisableTotpAsync(DateTime disabledUtc, Guid keptSessionId, CancellationToken cancellationToken);

    /// <summary>Replaces every recovery code with a new set, in one transaction under the lock of the owner row, while the owner exists
    /// and, when <paramref name="requireTotp"/>, an authenticator is set up.</summary>
    /// <param name="recoveryCodes">The new recovery codes (hashes only)</param>
    /// <param name="requireTotp">True in the local mode, where the codes stand in for the authenticator only; false in the internet mode,
    /// where the owner may have a passkey instead</param>
    /// <returns>False, and nothing written, when no owner exists or the authenticator required is not set up</returns>
    Task<bool> ReplaceRecoveryCodesAsync(IReadOnlyList<OwnerRecoveryCode> recoveryCodes, bool requireTotp, CancellationToken cancellationToken);

    /// <summary>The recovery codes that were not used yet.</summary>
    Task<IReadOnlyList<OwnerRecoveryCode>> ListUnusedRecoveryCodesAsync(CancellationToken cancellationToken);

    /// <summary>Marks one recovery code as used, only while it is unused.</summary>
    /// <returns>False when it was used already (also by a parallel request) or no longer exists</returns>
    Task<bool> TryUseRecoveryCodeAsync(Guid id, DateTime usedUtc, CancellationToken cancellationToken);
}
