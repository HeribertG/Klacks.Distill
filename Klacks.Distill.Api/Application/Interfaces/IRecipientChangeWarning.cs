// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Warns the current notification recipient before its bot or chat is replaced or removed (security alerts, delivery L10).
/// </summary>
public interface IRecipientChangeWarning
{
    /// <summary>Writes the change to the sign-in log and sends the waiting security alerts to the recipient still stored; never throws for a failed delivery.</summary>
    /// <param name="kind"><see cref="SignInEventKind.NotificationRecipientChanged"/> or <see cref="SignInEventKind.NotificationRecipientRemoved"/></param>
    /// <param name="device">The device and address of the request</param>
    Task WarnAsync(SignInEventKind kind, SignInDevice device, CancellationToken cancellationToken);
}
