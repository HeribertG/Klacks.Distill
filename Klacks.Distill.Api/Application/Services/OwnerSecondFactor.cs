// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The checks and the material of the second factor (login design §7.1), shared by sign-in, step-up, set-up and removal. A stored
/// secret that the key ring cannot open (a lost or replaced key ring) is treated as a wrong code and logged by the exception type only,
/// so the caller answers as for a wrong code and never with 500. Recovery codes are stored only as salted password hashes of their
/// normalized form; the codes in clear exist only in the one answer that shows them.
/// </summary>
/// <param name="secrets">Encrypts and opens the authenticator secret</param>
/// <param name="hasher">Hashes and checks the recovery codes</param>
/// <param name="factors">Reads the unused recovery codes</param>
/// <param name="logger">Receives the exception type of a secret that could not be opened</param>
public sealed class OwnerSecondFactor(
    ISecretProtector secrets,
    IOwnerPasswordHasher hasher,
    IOwnerSecondFactorRepository factors,
    ILogger<OwnerSecondFactor> logger)
{
    /// <param name="owner">The owner row with its authenticator</param>
    /// <param name="code">The typed code</param>
    /// <param name="nowUtc">The moment of the check</param>
    /// <returns>The step the code belongs to, not yet stored; null when it is wrong, used already or no authenticator is set up</returns>
    public long? MatchTotp(OwnerAccount owner, string? code, DateTime nowUtc)
    {
        if (!owner.HasTotp)
        {
            return null;
        }

        try
        {
            return Base32.TryDecode(secrets.Unprotect(owner.ProtectedTotpSecret!), out var secret)
                ? Totp.Match(secret, code, nowUtc, owner.TotpLastStep)
                : null;
        }
        catch (CryptographicException exception)
        {
            logger.LogError("The authenticator secret could not be opened ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    /// <param name="base32Secret">The secret of a set-up that waits for its confirmation</param>
    /// <param name="code">The typed code</param>
    /// <param name="nowUtc">The moment of the check</param>
    public static long? MatchPending(string base32Secret, string? code, DateTime nowUtc) =>
        Base32.TryDecode(base32Secret, out var secret) ? Totp.Match(secret, code, nowUtc, null) : null;

    /// <param name="typed">The typed recovery code</param>
    /// <returns>The unused stored code it matches, or null</returns>
    public async Task<OwnerRecoveryCode?> MatchRecoveryCodeAsync(string? typed, CancellationToken cancellationToken)
    {
        var code = RecoveryCodes.Normalize(typed);
        if (code is null)
        {
            return null;
        }

        foreach (var stored in await factors.ListUnusedRecoveryCodesAsync(cancellationToken))
        {
            if (hasher.Verify(stored.CodeHash, code) != OwnerPasswordCheck.Wrong)
            {
                return stored;
            }
        }

        return null;
    }

    /// <summary>A new secret for a set-up, in Base32, with its otpauth address.</summary>
    /// <param name="expiresUtc">When the set-up expires</param>
    /// <param name="enrolmentId">The id the setup of the internet mode must name; null for a signed-in session</param>
    public static PendingTotpEnrolment NewEnrolment(DateTime expiresUtc, string? enrolmentId) =>
        new(Base32.Encode(Totp.NewSecret()), expiresUtc, enrolmentId);

    /// <param name="base32Secret">The confirmed secret</param>
    /// <returns>The secret encrypted with the key ring, for the owner row</returns>
    public string Protect(string base32Secret) => secrets.Protect(base32Secret);

    /// <summary>A new set of recovery codes: the codes in clear for the one answer that shows them, and their rows with hashes
    /// only.</summary>
    /// <param name="nowUtc">The creation time of the rows</param>
    public NewRecoveryCodes NewRecoveryCodes(DateTime nowUtc)
    {
        var plain = RecoveryCodes.Generate();
        var rows = plain
            .Select(code => new OwnerRecoveryCode
            {
                Id = Guid.NewGuid(),
                OwnerId = SingleRowIds.OwnerAccount,
                CodeHash = hasher.Hash(RecoveryCodes.Normalize(code)!),
                CreatedUtc = nowUtc,
            })
            .ToList();
        return new NewRecoveryCodes(plain, rows);
    }
}
