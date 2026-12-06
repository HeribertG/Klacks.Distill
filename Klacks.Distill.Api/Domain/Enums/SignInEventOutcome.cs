// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How the recorded step ended. A lock row is <c>Failed</c>, like the failed attempt that set it. <c>Announced</c> is a protected change
/// asked for in a restricted session (signed in with a recovery code, or with a passkey still in its wait): it is not done but announced,
/// and may be done from that session only after <see cref="Constants.RecoveryRestrictionDefaults.WaitHours"/> hours. <c>Reminder</c> is a
/// reminder of a change (or a passkey) that still waits, written <see cref="Constants.RecoveryRestrictionDefaults.FirstReminderHours"/>
/// hours after the announcement and <see cref="Constants.RecoveryRestrictionDefaults.LastReminderHoursBefore"/> hours before its end. Stored as a small integer: append new
/// values at the end, never renumber.
/// </summary>
public enum SignInEventOutcome : short
{
    Succeeded = 0,
    Failed = 1,
    Announced = 2,
    Reminder = 3,
}
