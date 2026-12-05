// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The extension point for later kinds of notifications: whether a kind waits for the quiet hours and the cap between two messages
/// (<see cref="OwnerNotificationSchedule"/>). The four situations follow the schedule, and so does a kind this rule does not know, so a
/// kind that is added later cannot slip past the cap by being forgotten here. <see cref="OwnerNotificationKind.Security"/> is the one
/// kind that does not: a security alert goes at once, also at night, with its own hourly limit, and it is no situation of the
/// overview (bell, assistant, greeting) and no condition of the ledger.
/// </summary>
public static class OwnerNotificationKindRules
{
    /// <param name="kind">The notification kind</param>
    public static bool FollowsSchedule(OwnerNotificationKind kind) => kind switch
    {
        OwnerNotificationKind.DeadlineSoon => true,
        OwnerNotificationKind.SignInLost => true,
        OwnerNotificationKind.BudgetUsedUp => true,
        OwnerNotificationKind.FetchFailing => true,
        OwnerNotificationKind.Security => false,
        _ => true,
    };

    /// <param name="kind">The notification kind</param>
    public static bool IsSecurityAlert(OwnerNotificationKind kind) => kind == OwnerNotificationKind.Security;
}
