// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Where a message reference stands. <see cref="Expired"/> is a bare mail reference: its note, its text and its Message-ID are gone
/// after the retention period and only ids and times stay, because the mailbox position has not passed it yet and the mailbox would
/// deliver it again; a later purge run removes it. A chat reference is never bare. Stored as a number: append new values at the end,
/// never renumber.
/// </summary>
public enum ProcessingState
{
    Pending = 0,
    Distilled = 1,
    Bulk = 2,
    Failed = 3,
    Expired = 4,
}
