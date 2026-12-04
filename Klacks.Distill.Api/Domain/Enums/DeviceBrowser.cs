// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The browser of a signed-in device, from a closed list; the raw User-Agent is never stored. Stored as a small integer: append new
/// values at the end, never renumber.
/// </summary>
public enum DeviceBrowser : short
{
    Other = 0,
    Safari = 1,
    Chrome = 2,
    Edge = 3,
    Firefox = 4,
}
