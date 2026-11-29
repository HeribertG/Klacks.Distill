// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the supervisor knows about one linked-device account, in memory only (design D5 counters, D7 states): whether its helper runs
/// and is connected, the last server traffic it reported, how many notes it produced since Distill started, its last reported state,
/// the end of a temporary ban, whether the restarts were stopped (crashing or rejected), and the helper's version and build time.
/// </summary>
public sealed record LinkedDeviceSessionSnapshot(
    Guid AccountId,
    HelperNetwork Network,
    bool Running,
    bool Connected,
    DateTime? LastServerTrafficUtc,
    int Notified,
    HelperNetworkState? State,
    DateTime? BannedUntilUtc,
    bool RestartsStopped,
    string? HelperVersion,
    DateTime? HelperBuiltUtc);
