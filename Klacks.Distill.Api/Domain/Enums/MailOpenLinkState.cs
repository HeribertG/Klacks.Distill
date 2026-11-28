// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Whether the notes of a Microsoft mailbox can be opened in Outlook on the web. <see cref="NeedsRenewal"/>: Microsoft no longer
/// accepts the extra permission; the mailbox itself is still read. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum MailOpenLinkState
{
    NotSetUp = 0,
    Enabled = 1,
    NeedsRenewal = 2,
}
