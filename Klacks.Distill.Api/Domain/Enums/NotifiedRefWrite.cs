// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The result of storing a reference together with its note: both added in one transaction, a reference with the same external id
/// exists already (nothing written), or the account is gone (nothing written).
/// </summary>
public enum NotifiedRefWrite
{
    Added = 0,
    Duplicate = 1,
    AccountGone = 2,
}
