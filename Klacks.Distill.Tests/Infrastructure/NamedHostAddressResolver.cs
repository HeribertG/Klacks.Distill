// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Infrastructure.Security;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A resolver for tests: an address resolves to itself, a known name to the addresses set for it (which a test may change, like a
/// DNS answer that changes later), and any other name fails like a name the server cannot resolve.
/// </summary>
internal sealed class NamedHostAddressResolver : IHostAddressResolver
{
    internal Dictionary<string, IPAddress[]> Names { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal List<string> Asked { get; } = [];

    public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        lock (Asked)
        {
            Asked.Add(host);
        }

        if (IPAddress.TryParse(host, out var literal))
        {
            return Task.FromResult<IPAddress[]>([literal]);
        }

        return Names.TryGetValue(host, out var addresses)
            ? Task.FromResult(addresses)
            : throw new SocketException((int)SocketError.HostNotFound);
    }
}
