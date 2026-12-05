// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The WebAuthn relying party of the internet mode (login design §5): it writes the options of a ceremony and checks the browser's
/// answer against them, the public origin and the host of <c>Distill:Deployment:PublicOrigin</c>. Options and answers travel as the
/// JSON the browser uses; no library type leaves the implementation. Every check failure, a malformed answer included, is answered
/// with null, never with an exception.
/// </summary>
public interface IPasskeyRelyingParty
{
    /// <summary>Options of a registration: a discoverable credential with user verification, no attestation.</summary>
    /// <param name="existingCredentialIds">The owner's passkeys, so an authenticator that holds one already is not offered again</param>
    /// <returns>The options as JSON</returns>
    string CreateRegistrationOptions(IReadOnlyList<byte[]> existingCredentialIds);

    /// <summary>Options of an assertion with user verification.</summary>
    /// <param name="allowedCredentialIds">The passkeys that may answer; empty for a sign-in without a user name</param>
    /// <returns>The options as JSON</returns>
    string CreateAssertionOptions(IReadOnlyList<byte[]> allowedCredentialIds);

    /// <param name="optionsJson">The options of the ceremony</param>
    /// <param name="credential">The browser's answer to the registration</param>
    /// <returns>The new passkey's data, or null when the answer does not pass</returns>
    Task<VerifiedPasskeyRegistration?> VerifyRegistrationAsync(string optionsJson, JsonElement credential, CancellationToken cancellationToken);

    /// <param name="assertion">The browser's answer to an assertion</param>
    /// <returns>The credential id the answer names, or null when it names none that can be read</returns>
    byte[]? ReadCredentialId(JsonElement assertion);

    /// <param name="optionsJson">The options of the ceremony</param>
    /// <param name="assertion">The browser's answer</param>
    /// <param name="passkey">The stored passkey the answer names</param>
    /// <returns>The signature counter the authenticator signed, or null when the answer does not pass</returns>
    Task<long?> VerifyAssertionAsync(string optionsJson, JsonElement assertion, OwnerPasskey passkey, CancellationToken cancellationToken);
}
