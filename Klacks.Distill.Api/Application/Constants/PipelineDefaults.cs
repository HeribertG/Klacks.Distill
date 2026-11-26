// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

public static class PipelineDefaults
{
    public const int MaxMessageAttempts = 3;
    public const int NoteRetentionDays = 90;
    public const int NoteListLimit = 100;
    public const int FailedListLimit = 100;
    public const int BulkListLimit = 100;
}
