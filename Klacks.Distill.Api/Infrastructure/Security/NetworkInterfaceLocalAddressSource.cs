// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.NetworkInformation;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Reads the addresses of the network interfaces of the machine (or container) Distill runs in and keeps them for a short time,
/// so a check at every connection does not walk the interfaces again. When the interfaces cannot be read, the last list stays.
/// </summary>
/// <param name="time">The clock</param>
/// <param name="logger">Logs that the interfaces could not be read</param>
public sealed class NetworkInterfaceLocalAddressSource(TimeProvider time, ILogger<NetworkInterfaceLocalAddressSource> logger)
    : ILocalAddressSource
{
    private const int RefreshSeconds = 60;

    private volatile LocalAddressSnapshot _snapshot = new(new HashSet<IPAddress>(), DateTimeOffset.MinValue);

    public bool IsOwnAddress(IPAddress address)
    {
        var snapshot = _snapshot;
        var now = time.GetUtcNow();
        if (now - snapshot.ReadAt >= TimeSpan.FromSeconds(RefreshSeconds))
        {
            snapshot = new LocalAddressSnapshot(Read() ?? snapshot.Addresses, now);
            _snapshot = snapshot;
        }

        return snapshot.Addresses.Contains(PrivateDestinationRule.Normalise(address));
    }

    private HashSet<IPAddress>? Read()
    {
        try
        {
            return
            [
                .. NetworkInterface.GetAllNetworkInterfaces()
                    .SelectMany(network => network.GetIPProperties().UnicastAddresses)
                    .Select(unicast => PrivateDestinationRule.Normalise(WithoutScope(unicast.Address))),
            ];
        }
        catch (NetworkInformationException exception)
        {
            logger.LogWarning("The network interfaces could not be read ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    private static IPAddress WithoutScope(IPAddress address) =>
        address is { AddressFamily: System.Net.Sockets.AddressFamily.InterNetworkV6, ScopeId: not 0 }
            ? new IPAddress(address.GetAddressBytes())
            : address;
}
