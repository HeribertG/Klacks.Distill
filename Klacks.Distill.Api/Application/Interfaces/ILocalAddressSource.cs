// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The addresses of the network interfaces of the machine (or container) Distill runs in.
/// </summary>
public interface ILocalAddressSource
{
    /// <summary>True when the address belongs to one of the own network interfaces.</summary>
    bool IsOwnAddress(IPAddress address);
}
