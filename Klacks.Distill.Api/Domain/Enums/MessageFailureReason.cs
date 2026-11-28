// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Why a message reference ended failed. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum MessageFailureReason
{
    /// <summary>
    /// Every failure other than a skip: the attempts were used up (also for a mail the reader could not read), a waiting chat message
    /// was gone at its source, or a message was refused from AI; also every failure recorded before this field existed.
    /// </summary>
    Other = 0,

    /// <summary>
    /// A mail whose processing failed in the maximum number of passes in a row was recorded as failed and skipped.
    /// </summary>
    SkippedAfterFailedPasses = 1,
}
