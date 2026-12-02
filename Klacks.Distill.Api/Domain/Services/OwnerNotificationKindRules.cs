// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The extension point for later kinds of notifications: whether a kind waits for the quiet hours and the cap between two messages
/// (<see cref="OwnerNotificationSchedule"/>). All four kinds of today follow the schedule, and so does a kind this rule does not know,
/// so a kind that is added later cannot slip past the cap by being forgotten here. The dispatcher reserves and sends only kinds that
/// follow the schedule.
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
        _ => true,
    };
}
