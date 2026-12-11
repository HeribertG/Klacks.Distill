// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The server's own addresses as a fixed list, for tests of the approved private destinations.
/// </summary>
internal sealed class FixedLocalAddressSource(params string[] addresses) : ILocalAddressSource
{
    private readonly HashSet<IPAddress> _addresses = [.. addresses.Select(IPAddress.Parse)];

    public bool IsOwnAddress(IPAddress address) => _addresses.Contains(address);

    public bool IsInterfaceAddress(IPAddress address) => _addresses.Contains(address);
}
