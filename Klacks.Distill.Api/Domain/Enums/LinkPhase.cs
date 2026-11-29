// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Where a link stands: waiting for the helper's first step, showing a step, linked, or ended without a link.
/// </summary>
public enum LinkPhase
{
    Waiting = 0,
    Step = 1,
    Done = 2,
    Failed = 3,
}
