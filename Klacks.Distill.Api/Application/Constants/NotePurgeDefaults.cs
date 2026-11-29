// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Bounds of one run of the retention purge: at most <see cref="MaxBatchesPerPass"/> batches of <see cref="BatchSize"/> references,
/// with <see cref="BatchPauseMilliseconds"/> between two full batches, so a first run over thousands of old rows never holds a long
/// lock and the rest is taken by the next pass.
/// </summary>
public static class NotePurgeDefaults
{
    public const int BatchSize = 500;
    public const int MaxBatchesPerPass = 20;
    public const int BatchPauseMilliseconds = 200;

    public static readonly TimeSpan BatchPause = TimeSpan.FromMilliseconds(BatchPauseMilliseconds);
}
