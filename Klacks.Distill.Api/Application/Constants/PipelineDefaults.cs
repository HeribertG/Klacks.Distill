// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Limits of a pass. <see cref="MaxFailedPassesPerMail"/>: after that many passes in a row that failed while one and the same mail of a
/// mailbox was processed, that mail is recorded as failed without its text and the mailbox moves past it.
/// <see cref="FailedUsageWritesBeforeModelGateCloses"/>: after that many token usage writes in a row that failed in this process, no
/// further model call is made until a usage write succeeds again (<see cref="Services.UsageRecordingBreaker"/>).
/// </summary>
public static class PipelineDefaults
{
    public const int MaxMessageAttempts = 3;
    public const int MaxFailedPassesPerMail = 3;
    public const int FailedUsageWritesBeforeModelGateCloses = 3;
    public const int NoteRetentionDays = 90;
}
