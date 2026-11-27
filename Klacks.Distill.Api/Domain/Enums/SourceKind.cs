// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What kind of source an account reads. Stored as a number: append new values at the end, never renumber. The next value (2) is
/// reserved for Telegram, which is read only in <see cref="SourceProcessingMode.NotifyOnly"/>; it is added with its connector.
/// </summary>
public enum SourceKind
{
    Imap = 0,
    Slack = 1,
}
