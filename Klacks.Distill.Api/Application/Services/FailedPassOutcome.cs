// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// What a failure raised while one mail was processed leads to in the mailbox's pass.
/// </summary>
internal enum FailedPassOutcome
{
    /// <summary>Nothing is skipped (the failure does not count, or the pass was counted below the limit); the failure ends the pass.</summary>
    NotSkipped,

    /// <summary>The mail was recorded as failed after the last counted pass; the pass moves past it.</summary>
    RecordedAsFailed,

    /// <summary>The mail had already been handled (its reference is stored and not pending): nothing was written; the pass moves past it.</summary>
    AlreadyHandled,
}
