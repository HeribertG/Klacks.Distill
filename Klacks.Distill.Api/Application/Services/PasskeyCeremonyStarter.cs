// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Starts a passkey ceremony: the relying party writes the options with a new challenge, the store keeps them for
/// <see cref="PasskeyDefaults.CeremonyMinutes"/> minutes under a new random id, bound to the purpose and, for a step-up or a
/// registration, to the session that asked; the registration of the setup has no session and is bound to the one setup slot.
/// </summary>
/// <param name="relyingParty">Writes the options</param>
/// <param name="ceremonies">Keeps the waiting ceremony</param>
/// <param name="time">The start of the ceremony</param>
public sealed class PasskeyCeremonyStarter(IPasskeyRelyingParty relyingParty, IPasskeyCeremonyStore ceremonies, TimeProvider time)
{
    /// <param name="purpose">Sign-in or step-up</param>
    /// <param name="sessionId">The session of a step-up; null for a sign-in</param>
    /// <param name="allowedCredentialIds">The passkeys that may answer; empty for a sign-in without a user name</param>
    public StartedPasskeyCeremony StartAssertion(
        PasskeyCeremonyPurpose purpose, Guid? sessionId, IReadOnlyList<byte[]> allowedCredentialIds) =>
        Begin(purpose, sessionId, relyingParty.CreateAssertionOptions(allowedCredentialIds));

    /// <param name="sessionId">The session that registers the passkey</param>
    /// <param name="existingCredentialIds">The owner's passkeys</param>
    public StartedPasskeyCeremony StartRegistration(Guid sessionId, IReadOnlyList<byte[]> existingCredentialIds) =>
        Begin(PasskeyCeremonyPurpose.Registration, sessionId, relyingParty.CreateRegistrationOptions(existingCredentialIds));

    /// <summary>The registration of the first passkey by the setup of the internet mode: no owner and no passkey exist yet.</summary>
    public StartedPasskeyCeremony StartSetupRegistration() =>
        Begin(PasskeyCeremonyPurpose.SetupRegistration, null, relyingParty.CreateRegistrationOptions([]));

    private StartedPasskeyCeremony Begin(PasskeyCeremonyPurpose purpose, Guid? sessionId, string optionsJson)
    {
        var expires = time.GetUtcNow().UtcDateTime.AddMinutes(PasskeyDefaults.CeremonyMinutes);
        var id = ceremonies.Begin(new PendingPasskeyCeremony(purpose, sessionId, optionsJson, expires));
        return new StartedPasskeyCeremony(id, optionsJson);
    }
}
