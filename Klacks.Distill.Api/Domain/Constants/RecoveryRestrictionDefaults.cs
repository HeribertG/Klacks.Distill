// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed times of the recovery restriction (security review 2026-12-06): a protected change asked for in a restricted session is
/// announced and may be done from such a session only <see cref="WaitHours"/> hours later, and then for <see cref="ValidityHours"/>
/// hours; afterwards it has to be asked for again. A passkey added in a restricted session waits as long before it counts as the
/// owner's. The owner is reminded of every change or passkey that still waits <see cref="FirstReminderHours"/> hours after it was
/// announced and <see cref="LastReminderHoursBefore"/> hours before its wait ends.
/// </summary>
public static class RecoveryRestrictionDefaults
{
    public const int WaitHours = 48;
    public const int ValidityHours = 72;
    public const int FirstReminderHours = 24;
    public const int LastReminderHoursBefore = 2;
    public const short FirstReminderStage = 1;
    public const short LastReminderStage = 2;
}
