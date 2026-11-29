// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Design D7, a watchdog on traffic, not on liveness. A helper whose last heartbeat (or, before the first one, its start) is
/// <see cref="LinkedDeviceDefaults.HeartbeatMissingSeconds"/> old is killed and restarted. A connected helper whose last server traffic
/// is <see cref="LinkedDeviceDefaults.SignalTrafficStaleMinutes"/> old is stale (Signal's permanent connection): the supervisor sends
/// <c>disconnect</c> and <c>connect stay</c> once, and restarts the helper instead when that already happened within
/// <see cref="LinkedDeviceDefaults.SignalReconnectWindowMinutes"/> minutes. Pure.
/// </summary>
public static class HelperWatchdog
{
    public static bool HeartbeatMissing(DateTime nowUtc, DateTime startedUtc, DateTime? lastHeartbeatUtc) =>
        nowUtc - (lastHeartbeatUtc ?? startedUtc) >= TimeSpan.FromSeconds(LinkedDeviceDefaults.HeartbeatMissingSeconds);

    public static bool TrafficStale(DateTime nowUtc, bool connected, DateTime? lastServerTrafficUtc) =>
        connected && lastServerTrafficUtc is { } traffic
        && nowUtc - traffic >= TimeSpan.FromMinutes(LinkedDeviceDefaults.SignalTrafficStaleMinutes);

    public static bool RestartInsteadOfReconnect(DateTime nowUtc, DateTime? lastReconnectUtc) =>
        lastReconnectUtc is { } last && nowUtc - last < TimeSpan.FromMinutes(LinkedDeviceDefaults.SignalReconnectWindowMinutes);
}
