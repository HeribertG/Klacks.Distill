// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The four urgent situations Distill tells its owner about without being asked. Stored as its number: never reorder or renumber.
/// </summary>
public enum OwnerNotificationKind : short
{
    DeadlineSoon = 0,
    SignInLost = 1,
    BudgetUsedUp = 2,
    FetchFailing = 3,
}
