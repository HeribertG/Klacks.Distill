// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum ProviderConnectivity
{
    Unknown = 0,
    Reachable = 1,
    ReachableNeedsKey = 2,
    Unreachable = 3,
}
