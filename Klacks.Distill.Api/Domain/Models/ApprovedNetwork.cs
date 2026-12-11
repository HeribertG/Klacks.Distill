// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One approved destination in the form the connect guard reads: the parsed network and the port the approval is narrowed to.
/// </summary>
/// <param name="Network">The approved address or network</param>
/// <param name="Port">The one approved port; null approves every port</param>
public readonly record struct ApprovedNetwork(IPNetwork Network, int? Port);
