// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Process-wide brake on password checks of the owner (sign-in and password change). An attempt is counted as failed when it is
/// reserved, before the password is checked, so parallel attempts cannot slip past the limit; <see cref="Succeeded"/> clears the count.
/// </summary>
public interface ILoginThrottle
{
    /// <summary>
    /// Reserves one attempt. Returns null when the attempt may go ahead; otherwise the time until the lock ends (nothing is counted then).
    /// </summary>
    TimeSpan? TryReserve();

    void Succeeded();
}
