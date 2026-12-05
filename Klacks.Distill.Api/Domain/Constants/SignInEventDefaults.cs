// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The sign-in log keeps a row <see cref="RetentionDays"/> days (owner decision F9, with the full address); the sweep of the log and of
/// the stale brake rows runs every <see cref="SweepIntervalHours"/> hours.
/// </summary>
public static class SignInEventDefaults
{
    public const int RetentionDays = 180;
    public const int SweepIntervalHours = 6;
}
