// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Design D1 as Distill's policy (the helper only does what it is told): Signal stays connected; WhatsApp drains every configured
/// interval (the first drain at once) and stays connected only until the "stay after link" time; three drains in a row that end
/// without a complete queue mean the network is unreachable. One instance per account keeps that count.
/// </summary>
public sealed class HelperConnectionPolicy
{
    private int _incompleteInARow;

    public static bool StaysConnected(HelperNetwork network, DateTime nowUtc, DateTime? stayUntilUtc) =>
        network == HelperNetwork.Signal || (stayUntilUtc is { } until && nowUtc < until);

    public static DateTime NextDrainUtc(DateTime? lastDrainStartUtc, DateTime nowUtc, int drainMinutes) =>
        lastDrainStartUtc is { } last ? last.AddMinutes(drainMinutes) : nowUtc;

    /// <returns>True when this was the third incomplete drain in a row</returns>
    public bool DrainEnded(bool completed)
    {
        _incompleteInARow = completed ? 0 : _incompleteInARow + 1;
        return _incompleteInARow >= LinkedDeviceDefaults.DrainsWithoutCompletionForUnreachable;
    }
}
