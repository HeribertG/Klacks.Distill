// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Looks a host name up once, so the owner sees the addresses before one of them is approved.
/// </summary>
public interface IDestinationNameLookup
{
    /// <summary>The addresses the name resolves to; empty when it resolves to none.</summary>
    Task<IReadOnlyList<IPAddress>> LookUpAsync(string hostName, CancellationToken cancellationToken);
}
