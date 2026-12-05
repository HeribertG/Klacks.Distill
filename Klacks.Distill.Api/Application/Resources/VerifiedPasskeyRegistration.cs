// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A registration answer that passed every check.
/// </summary>
/// <param name="CredentialId">The credential id the authenticator chose</param>
/// <param name="PublicKey">The COSE public key</param>
/// <param name="SignCount">The first signature counter</param>
/// <param name="AaGuid">The authenticator model</param>
/// <param name="Transports">How the authenticator can be reached, from the closed list</param>
public sealed record VerifiedPasskeyRegistration(
    byte[] CredentialId, byte[] PublicKey, long SignCount, Guid AaGuid, PasskeyTransports Transports)
{
    public override string ToString() => nameof(VerifiedPasskeyRegistration);
}
