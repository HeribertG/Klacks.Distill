// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How a passkey's authenticator can be reached, from the closed WebAuthn list; the browser's own words are never stored. Stored as a
/// small integer of flags: append new values as the next free bit, never renumber.
/// </summary>
[Flags]
public enum PasskeyTransports : short
{
    None = 0,
    Usb = 1,
    Nfc = 2,
    Ble = 4,
    SmartCard = 8,
    Hybrid = 16,
    Internal = 32,
}
