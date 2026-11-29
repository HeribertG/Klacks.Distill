// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The line handler of a linking helper: until the supervisor adopted the helper (<see cref="Adopt"/>), a message is refused as
/// "account gone" (the network delivers it again later) and a deletion is ignored, because the device may belong to another account
/// than the one being re-linked; afterwards every line goes to the supervisor.
/// </summary>
/// <param name="target">The supervisor's handler</param>
public sealed class LinkingLineHandler(IHelperLineHandler target) : IHelperLineHandler
{
    private volatile bool _adopted;

    public void Adopt() => _adopted = true;

    public Task<LinkedDeviceIntakeOutcome> HandleMessageAsync(
        Guid accountId, HelperNetwork network, LinkedDeviceMessage message, CancellationToken cancellationToken) =>
        _adopted
            ? target.HandleMessageAsync(accountId, network, message, cancellationToken)
            : Task.FromResult(LinkedDeviceIntakeOutcome.AccountGone);

    public Task HandleRevokedAsync(Guid accountId, HelperNetwork network, string externalId, CancellationToken cancellationToken) =>
        _adopted ? target.HandleRevokedAsync(accountId, network, externalId, cancellationToken) : Task.CompletedTask;
}
