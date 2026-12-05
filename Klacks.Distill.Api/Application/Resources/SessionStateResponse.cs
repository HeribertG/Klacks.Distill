// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the sign-in page needs before anything else: whether an owner exists and whether this request carries a valid session; for a
/// signed-in session also whether a profile picture is stored.
/// </summary>
/// <param name="State">Setup still open, signed out or signed in</param>
/// <param name="PasswordMinLength">Shortest allowed owner password</param>
/// <param name="PasswordMaxLength">Longest allowed owner password</param>
/// <param name="HasProfilePicture">True only for a signed-in session while a picture is stored; always false otherwise</param>
/// <param name="ProfilePictureVersion">The stored picture's time in Unix milliseconds, so the UI can ask for a new copy when it
/// changes; null without a picture and always null without a signed-in session</param>
/// <param name="SetupCodeRequired">True only while the setup is open in the internet mode: the setup must name the one-time code</param>
/// <param name="SecondFactorRequired">True when the sign-in needs an authenticator or recovery code with the password (the owner has an
/// authenticator, or the internet mode), and while the setup of the internet mode is open (it sets up the authenticator); false for a
/// signed-in session</param>
/// <param name="PasskeysEnabled">True in the internet mode, the only mode with passkeys (WebAuthn takes no IP address as its host); the UI
/// offers passkeys only then</param>
public sealed record SessionStateResponse(
    SessionState State,
    int PasswordMinLength,
    int PasswordMaxLength,
    bool HasProfilePicture,
    long? ProfilePictureVersion,
    bool SetupCodeRequired,
    bool SecondFactorRequired,
    bool PasskeysEnabled);
