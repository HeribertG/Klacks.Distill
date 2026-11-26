// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Whether the credential of an account could be produced, and if not, why.
/// </summary>
public enum MailboxCredentialStatus
{
    Resolved = 0,
    Unreadable = 1,
    SignInRequired = 2,
    SignInNotConfigured = 3,
    SignInServiceUnreachable = 4,
}
