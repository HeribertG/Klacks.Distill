// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of the owner's release of the sign-in halt of a mailbox.
/// </summary>
public enum ReleaseSignInHaltResult
{
    Released = 0,
    UnknownAccount = 1,
    NotHalted = 2,
}
