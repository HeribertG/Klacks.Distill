// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How a write of a sender block rule ended: saved, or why it was refused.
/// </summary>
public enum SenderBlockWriteOutcome
{
    Saved = 0,
    NotFound = 1,
    LimitReached = 2,
    NotAMailNote = 3,
    ForgedSender = 4,
    SenderNotValid = 5,
    AlreadyExists = 6,
    DomainOfKnownService = 7,
}
