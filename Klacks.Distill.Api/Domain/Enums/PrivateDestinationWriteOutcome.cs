// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum PrivateDestinationWriteOutcome
{
    Saved = 0,
    NotFound = 1,
    NetworkNotValid = 2,
    NetworkNotPrivate = 3,
    NetworkNeverApprovable = 4,
    NetworkTaken = 5,
    PortNotValid = 6,
    PortRequired = 7,
    NoteNotValid = 8,
    LimitReached = 9,
    NotAvailableInLocalMode = 10,
}
