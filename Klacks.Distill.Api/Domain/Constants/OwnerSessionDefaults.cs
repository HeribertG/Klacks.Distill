// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed numbers of the server-side owner sessions (design 2026-12-02, section 4): a session ends after
/// <see cref="IdleHours"/> hours without a request and in any case <see cref="AbsoluteDays"/> days after the sign-in (owner decision
/// F1); a sign-in counts as fresh for <see cref="FreshMinutes"/> minutes; the last use is written at most once per
/// <see cref="TouchIntervalSeconds"/> seconds; at most <see cref="MaxActive"/> sessions are active (the longest unused one gives way);
/// ended rows are deleted <see cref="RetentionDays"/> days after they ended, by a sweep every <see cref="SweepIntervalHours"/> hours; the
/// cookie carries <see cref="TokenRandomBytes"/> random bytes; at most <see cref="UserAgentScanLength"/> characters of a User-Agent are
/// looked at to name the device.
/// </summary>
public static class OwnerSessionDefaults
{
    public const int IdleHours = 48;
    public const int AbsoluteDays = 7;
    public const int FreshMinutes = 15;
    public const int TouchIntervalSeconds = 60;
    public const int MaxActive = 10;
    public const int RetentionDays = 30;
    public const int SweepIntervalHours = 6;
    public const int TokenRandomBytes = 32;
    public const int UserAgentScanLength = 512;
}
