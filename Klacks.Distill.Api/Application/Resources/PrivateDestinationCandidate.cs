// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One address or network the owner could approve, and whether it can be approved.
/// </summary>
/// <param name="Network">The address, or the network in CIDR form, as it would be stored</param>
/// <param name="State">Whether it can be approved, needs a port, needs no approval or can never be approved</param>
public sealed record PrivateDestinationCandidate(string Network, PrivateDestinationClass State);
