// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What kind of source an account reads. Stored as a number: append new values at the end, never renumber. Telegram is read only in
/// <see cref="SourceProcessingMode.NotifyOnly"/> (its terms forbid using its content for AI).
/// </summary>
public enum SourceKind
{
    Imap = 0,
    Slack = 1,
    Telegram = 2,
}
