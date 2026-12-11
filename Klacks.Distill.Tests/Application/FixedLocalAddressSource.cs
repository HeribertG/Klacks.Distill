// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The server's own addresses as a fixed list, for tests of the approved private destinations. The addresses of the list are on
/// an own interface; <see cref="OwnButNotOnAnInterface"/> holds addresses that count as the server itself without being on one
/// (a neighbour in a container network, or any address while the interfaces could not be read).
/// </summary>
internal sealed class FixedLocalAddressSource(params string[] addresses) : ILocalAddressSource
{
    private readonly HashSet<IPAddress> _addresses = [.. addresses.Select(IPAddress.Parse)];

    internal HashSet<IPAddress> OwnButNotOnAnInterface { get; } = [];

    public bool IsOwnAddress(IPAddress address) => _addresses.Contains(address) || OwnButNotOnAnInterface.Contains(address);

    public bool IsInterfaceAddress(IPAddress address) => _addresses.Contains(address);
}
