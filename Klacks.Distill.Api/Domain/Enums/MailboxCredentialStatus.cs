// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Whether the credential of an account could be produced, and if not, why. <see cref="SignInAppRejected"/>: Microsoft rejected the
/// application id at a refresh; the stored sign-in is kept, the id has to be corrected.
/// </summary>
public enum MailboxCredentialStatus
{
    Resolved = 0,
    Unreadable = 1,
    SignInRequired = 2,
    SignInNotConfigured = 3,
    SignInServiceUnreachable = 4,
    SignInAppRejected = 5,
}
