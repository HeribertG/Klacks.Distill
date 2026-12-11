// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The addresses that belong to the installation itself: those of the network interfaces of the machine (or container) Distill
/// runs in and, in a container, the private networks those interfaces are attached to (the neighbouring containers).
/// </summary>
public interface ILocalAddressSource
{
    /// <summary>True when the address belongs to the installation itself.</summary>
    bool IsOwnAddress(IPAddress address);

    /// <summary>
    /// True when the address is known to be an address of one of the own network interfaces (false while the interfaces could
    /// not be read, and for the neighbours in a container network).
    /// </summary>
    bool IsInterfaceAddress(IPAddress address);
}
