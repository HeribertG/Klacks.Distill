// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Whether the helper of one network can run (design 8.1, D8): available, or the reason it is not; the version and build time from its
/// <c>hello</c>; its age in days and whether it is old enough to show the age warning (design section 6).
/// </summary>
/// <param name="Network">The network</param>
/// <param name="Available">Installed, verified, and its <c>hello</c> fits</param>
/// <param name="Reason">Null when available</param>
/// <param name="HelperVersion">From <c>hello</c>, null without one</param>
/// <param name="BuiltUtc">From <c>hello</c>, null without one</param>
/// <param name="AgeDays">Whole days since <paramref name="BuiltUtc"/></param>
/// <param name="AgeWarning">From 21 days (WhatsApp) or 60 days (Signal)</param>
/// <param name="Installable">Distill can install the helper itself (Signal only, no own path configured, a build for this machine)</param>
/// <param name="UpdateAvailable">An older release Distill installed is there; installing the built-in one replaces it</param>
public sealed record LinkedDeviceHelperInfo(
    HelperNetwork Network, bool Available, HelperUnavailableReason? Reason, string? HelperVersion, DateTime? BuiltUtc, int? AgeDays,
    bool AgeWarning, bool Installable = false, bool UpdateAvailable = false);
