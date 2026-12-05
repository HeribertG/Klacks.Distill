// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What Distill tells its owner about without being asked: the four urgent situations, which follow the quiet hours and the cap, and
/// <c>Security</c>, a security event of the sign-in log (delivery L10), which goes at once with a limit of its own. Stored as its number:
/// never reorder or renumber.
/// </summary>
public enum OwnerNotificationKind : short
{
    DeadlineSoon = 0,
    SignInLost = 1,
    BudgetUsedUp = 2,
    FetchFailing = 3,
    Security = 4,
}
