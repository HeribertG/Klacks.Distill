// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Stores what a session parsed: one message (its outcome decides ack or nack), or the deletion of a message by its sender.
/// </summary>
public interface IHelperLineHandler
{
    Task<LinkedDeviceIntakeOutcome> HandleMessageAsync(
        Guid accountId, HelperNetwork network, LinkedDeviceMessage message, CancellationToken cancellationToken);

    Task HandleRevokedAsync(Guid accountId, HelperNetwork network, string externalId, CancellationToken cancellationToken);
}
