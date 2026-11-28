// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a pending Microsoft sign-in is for: the mailbox itself (new or renewed), or the extra permission for the open links in Outlook.
/// </summary>
public enum MicrosoftSignInPurpose
{
    Mailbox = 0,
    OpenLinks = 1,
}
