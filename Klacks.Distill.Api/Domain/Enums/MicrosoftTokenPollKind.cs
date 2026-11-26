// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of one poll of the token endpoint during a device code sign-in. <see cref="SlowDown"/> comes from RFC 8628, not from
/// Microsoft's list; it means "still waiting, poll less often".
/// </summary>
public enum MicrosoftTokenPollKind
{
    Pending = 0,
    SlowDown = 1,
    Succeeded = 2,
    Declined = 3,
    Expired = 4,
    Failed = 5,
}
