// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the intake did with one helper line. Only <see cref="Stored"/>, <see cref="Duplicate"/>, <see cref="DroppedByRule"/> and
/// <see cref="TooOld"/> are acknowledged to the helper (an acknowledged line is stored, or a named rule passed it over: the bot switch,
/// or the retention floor that every chat source applies); the others are not.
/// </summary>
public enum LinkedDeviceIntakeOutcome
{
    Stored = 0,
    Duplicate = 1,
    DroppedByRule = 2,
    AccountGone = 3,
    Invalid = 4,
    StorageFailed = 5,
    TooOld = 6,
}
