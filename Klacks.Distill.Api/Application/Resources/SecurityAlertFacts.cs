// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What a security alert may say about one row of the sign-in log: codes from closed lists, the stored client address (the templates
/// print it only when it parses as an address, in its canonical form) and the local time. The string form names the kind only, so a
/// log line never shows the address.
/// </summary>
/// <param name="Kind">What the row records</param>
/// <param name="Method">The sign-in method, when one applies</param>
/// <param name="Platform">The device platform from the closed list</param>
/// <param name="Browser">The browser from the closed list</param>
/// <param name="Ip">The stored client address, or null</param>
/// <param name="LocalTime">The time of the row on the installation's wall clock</param>
/// <param name="AnnouncedEffectiveLocal">For a change announced by a restricted session, when it may be done, on the installation's wall
/// clock (for a reminder: when the change may be done or the passkey counts as the owner's); null for every other row</param>
/// <param name="Reminder">True for a reminder of a change or passkey that still waits</param>
public sealed record SecurityAlertFacts(
    SignInEventKind Kind,
    OwnerAuthMethod? Method,
    DevicePlatform Platform,
    DeviceBrowser Browser,
    string? Ip,
    TimeOnly LocalTime,
    DateTime? AnnouncedEffectiveLocal = null,
    bool Reminder = false)
{
    public override string ToString() => $"{nameof(SecurityAlertFacts)} {Kind}";
}
