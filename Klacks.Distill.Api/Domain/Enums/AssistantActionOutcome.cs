// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How an action ended. The first seven are stored in the audit table; Cancelled, Expired and Replaced describe a proposal that never
/// ran and are only sent to the client. The numbers never change.
/// </summary>
public enum AssistantActionOutcome
{
    Executed = 1,
    NothingToChange = 2,
    TargetGone = 3,
    AlreadyRunning = 4,
    Refused = 5,
    Failed = 6,
    ChangedMeanwhile = 7,
    Cancelled = 8,
    Expired = 9,
    Replaced = 10,
}
