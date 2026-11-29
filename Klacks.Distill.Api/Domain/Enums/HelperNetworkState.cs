// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The state a helper reports in its <c>state</c> line (contract section 4).
/// </summary>
public enum HelperNetworkState
{
    NotLinked = 0,
    Linking = 1,
    Idle = 2,
    Connecting = 3,
    Connected = 4,
    Outdated = 5,
    LoggedOut = 6,
    TempBanned = 7,
    KeysInUse = 8,
    PrimaryIdle = 9,
    Unreachable = 10,
}
