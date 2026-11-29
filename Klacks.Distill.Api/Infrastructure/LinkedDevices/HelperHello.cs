// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The first line of a helper: its contract version, its network, its own version and when it was built. None of it is secret.
/// </summary>
public sealed record HelperHello(int Major, int Minor, HelperNetwork Network, string HelperVersion, DateTime BuiltUtc);
