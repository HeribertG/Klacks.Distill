// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed times of the recovery restriction (security review 2026-12-06): a protected change asked for in a restricted session is
/// announced and may be done from such a session only <see cref="WaitHours"/> hours later, and then for <see cref="ValidityHours"/>
/// hours; afterwards it has to be asked for again. A passkey added in a restricted session waits as long before it counts as the
/// owner's.
/// </summary>
public static class RecoveryRestrictionDefaults
{
    public const int WaitHours = 48;
    public const int ValidityHours = 72;
}
