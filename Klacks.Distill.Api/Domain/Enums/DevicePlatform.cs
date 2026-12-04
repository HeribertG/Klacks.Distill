// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The platform of a signed-in device, from a closed list; the raw User-Agent is never stored. Stored as a small integer: append new
/// values at the end, never renumber.
/// </summary>
public enum DevicePlatform : short
{
    Unknown = 0,
    IPhone = 1,
    IPad = 2,
    Android = 3,
    Windows = 4,
    MacOs = 5,
    Linux = 6,
}
