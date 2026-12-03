// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How an action ended. The first seven are stored in the audit table; Cancelled is only sent to the client, when a turn's message
/// drops the open card or when a confirm's caller goes away while it waits for its turn (nothing ran then). A card that expires or is replaced by a newer one has no outcome: the client sees that itself (a confirm
/// answers 404, a new proposal names the replaced id). The numbers never change.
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
}
