// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

public enum HelperSessionEndKind
{
    Exited = 0,
    ProtocolFault = 1,
    Rejected = 2,
    TimedOut = 3,
    Stopped = 4,
    Faulted = 5,
}
