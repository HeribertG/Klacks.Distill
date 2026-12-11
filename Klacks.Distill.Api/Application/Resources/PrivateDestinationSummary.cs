// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One approved private destination as the settings show it.
/// </summary>
/// <param name="Id">The id of the entry</param>
/// <param name="Network">The address, or the network in CIDR form</param>
/// <param name="Port">The one approved port; null approves every port</param>
/// <param name="Note">The owner's own label</param>
public sealed record PrivateDestinationSummary(Guid Id, string Network, int? Port, string? Note);
