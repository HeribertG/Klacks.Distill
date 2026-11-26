// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of one poll of the token endpoint during a device code sign-in. <see cref="SlowDown"/> comes from RFC 8628, not from
/// Microsoft's list; it means "still waiting, poll less often". <see cref="Unavailable"/> means the poll got no usable answer
/// (network, timeout, a status other than 200 and 400, an unreadable body): the sign-in itself is not over, so the caller tries
/// again after the interval. <see cref="Failed"/> is final: Microsoft answered, and the answer ends the sign-in.
/// <see cref="ClientRejected"/> is final too: Microsoft rejected the configured application itself (<c>invalid_client</c> or
/// <c>unauthorized_client</c>, as 400 or 401), so the client id or the app registration must be corrected.
/// </summary>
public enum MicrosoftTokenPollKind
{
    Pending = 0,
    SlowDown = 1,
    Succeeded = 2,
    Declined = 3,
    Expired = 4,
    Failed = 5,
    Unavailable = 6,
    ClientRejected = 7,
}
