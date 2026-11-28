// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Limits of "mark all shown done": at least one note, at most <see cref="MaxBulkDoneCount"/> in one request (a larger backlog is
/// cleared in steps with a narrower filter).
/// </summary>
public static class NoteStateLimits
{
    public const int MinBulkDoneCount = 1;

    public const int MaxBulkDoneCount = 100_000;
}
