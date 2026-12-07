// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Checks the first passkey of the setup in the internet mode: the setup ceremony is taken once (only the id in the cookie of the latest
/// start matches it; missing, replaced or expired is <see cref="SetupOwnerResult.NoPendingEnrolment"/>, so the owner starts the step
/// again), and the relying party must accept the answer (challenge, origin, host, user presence and verification), else
/// <see cref="SetupOwnerResult.PasskeyRefused"/>; the ceremony is used up either way. The passkey it returns is not stored here: the setup
/// stores it with the owner in one transaction. It is trusted at once (no wait), as it is the owner's first way in.
/// </summary>
/// <param name="ceremonies">Hands out the setup ceremony once</param>
/// <param name="relyingParty">Checks the answer</param>
public sealed class SetupPasskeyRegistrar(IPasskeyCeremonyStore ceremonies, IPasskeyRelyingParty relyingParty)
{
    /// <param name="answer">The ceremony id, label and the browser's answer</param>
    /// <param name="label">The checked label</param>
    /// <param name="nowUtc">The moment of the setup, also the creation time of the passkey</param>
    public async Task<SetupPasskeyVerdict> RegisterAsync(
        SetupPasskeyAnswer answer, string label, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var ceremony = ceremonies.TakeFor(answer.CeremonyId, PasskeyCeremonyPurpose.SetupRegistration, null, nowUtc);
        if (ceremony is null)
        {
            return new SetupPasskeyVerdict(SetupOwnerResult.NoPendingEnrolment, null);
        }

        var verified = await relyingParty.VerifyRegistrationAsync(ceremony.OptionsJson, answer.Credential, cancellationToken);
        if (verified is null)
        {
            return new SetupPasskeyVerdict(SetupOwnerResult.PasskeyRefused, null);
        }

        return new SetupPasskeyVerdict(null, new OwnerPasskey
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            CredentialId = verified.CredentialId,
            PublicKey = verified.PublicKey,
            SignCount = verified.SignCount,
            AaGuid = verified.AaGuid,
            Label = label,
            Transports = verified.Transports,
            CreatedUtc = nowUtc,
        });
    }
}
