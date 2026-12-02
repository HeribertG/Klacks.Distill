// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The numbers of the owner notifications: quiet hours from <see cref="QuietStartHour"/> until <see cref="QuietEndHour"/> (local
/// time of the installation), at most one message per <see cref="MinHoursBetweenMessages"/> hours.
/// </summary>
public static class OwnerNotificationRules
{
    public const int QuietStartHour = 22;
    public const int QuietEndHour = 7;
    public const int MinHoursBetweenMessages = 2;
}
