// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The passkeys of the owner (login design §5): a ceremony (sign-in, step-up, registration) waits at most <see cref="CeremonyMinutes"/>
/// minutes and is used once; at most <see cref="MaxPendingSignInCeremonies"/> anonymous sign-in ceremonies and, apart from them, at
/// most <see cref="MaxPendingSessionCeremonies"/> ceremonies of a signed-in session wait at the same time. A
/// challenge has <see cref="ChallengeBytes"/> random bytes. The owner keeps at most <see cref="MaxPasskeys"/> passkeys, each with a
/// label of at most <see cref="LabelMaxLength"/> characters. A credential id is at most <see cref="CredentialIdMaxBytes"/> bytes
/// (WebAuthn level 3). The user handle of the one owner is the fixed <see cref="UserHandle"/>, so a device that registers again after
/// a reset replaces its old passkey instead of keeping two.
/// </summary>
public static class PasskeyDefaults
{
    public const int CeremonyMinutes = 5;
    public const int MaxPendingSignInCeremonies = 1024;
    public const int MaxPendingSessionCeremonies = 64;
    public const int ChallengeBytes = 32;
    public const int MaxPasskeys = 20;
    public const int LabelMaxLength = 64;
    public const int CredentialIdMaxBytes = 1023;
    public const int PublicKeyMaxBytes = 2048;
    public const string UserHandle = "distill-owner";
    public const string UserName = "owner";
    public const string RelyingPartyName = "Klacks Distill";
}
