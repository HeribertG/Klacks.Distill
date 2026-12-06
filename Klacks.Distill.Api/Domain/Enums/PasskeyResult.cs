// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How a passkey step ended: done; refused (the answer did not pass, without saying why); locked by the brake of the passkey way; no
/// owner exists yet; the label is empty, too long or holds a control character; the owner holds the most passkeys allowed; or the
/// passkey (or, for a step-up, any passkey) does not exist; or the removal was announced (restricted session, done after the wait).
/// </summary>
public enum PasskeyResult
{
    Done,
    Refused,
    Locked,
    SetupRequired,
    InvalidLabel,
    LimitReached,
    NotFound,
    Announced,
}
