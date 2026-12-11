// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Looks a host name up through the resolver the connect guard uses, so the owner sees the addresses the guard would see. A name
/// that cannot be resolved has no addresses.
/// </summary>
/// <param name="resolver">Resolves the host name</param>
public sealed class ResolverDestinationNameLookup(IHostAddressResolver resolver) : IDestinationNameLookup
{
    public async Task<IReadOnlyList<IPAddress>> LookUpAsync(string hostName, CancellationToken cancellationToken)
    {
        try
        {
            return await resolver.ResolveAsync(hostName, cancellationToken);
        }
        catch (Exception exception) when (exception is SocketException or ArgumentException)
        {
            return [];
        }
    }
}
