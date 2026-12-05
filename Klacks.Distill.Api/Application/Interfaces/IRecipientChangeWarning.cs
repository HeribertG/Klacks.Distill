// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Warns the current notification recipient before its bot or chat is replaced or removed, or before the switch silences it (security
/// alerts, delivery L10). Fail-open: a warning that cannot be delivered never stops the change.
/// </summary>
public interface IRecipientChangeWarning
{
    /// <summary>Writes the change to the sign-in log and sends it and the open security alerts to the recipient still stored.</summary>
    /// <param name="kind"><see cref="SignInEventKind.NotificationRecipientChanged"/> or <see cref="SignInEventKind.NotificationRecipientRemoved"/></param>
    /// <param name="device">The device and address of the request</param>
    Task WarnAsync(SignInEventKind kind, SignInDevice device, CancellationToken cancellationToken);

    /// <summary>
    /// The same warning (as a removal) before the switch is turned off, in the local mode only (in the internet mode the switch cannot
    /// silence security alerts) and only while the switch is still on.
    /// </summary>
    /// <param name="device">The device and address of the request</param>
    Task WarnBeforeSwitchOffAsync(SignInDevice device, CancellationToken cancellationToken);
}
