// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// The own addresses as they were read at one moment.
/// </summary>
/// <param name="Addresses">The addresses of the own network interfaces</param>
/// <param name="ContainerNetworks">In a container: the private networks the own interfaces are attached to; otherwise empty</param>
/// <param name="Known">False until the interfaces could be read once</param>
/// <param name="ReadAt">When they were read</param>
public sealed record LocalAddressSnapshot(
    IReadOnlySet<IPAddress> Addresses, IReadOnlyList<IPNetwork> ContainerNetworks, bool Known, DateTimeOffset ReadAt);
