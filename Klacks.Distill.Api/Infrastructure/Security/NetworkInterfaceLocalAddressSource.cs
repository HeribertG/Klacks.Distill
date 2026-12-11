// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.NetworkInformation;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Reads the addresses of the network interfaces of the machine (or container) Distill runs in and keeps them for a short time,
/// so a check at every connection does not walk the interfaces again. In a container the private networks the interfaces are
/// attached to count as the server itself too: the neighbours there are the installation's own services (the database, the
/// speech service, the reverse proxy, the host as gateway), not hosts of the owner's network. Until the interfaces could be read
/// once, every address counts as an own one, so nothing is opened by a network entry in the meantime (the narrower question
/// "is this address on an own interface", asked for public addresses, answers no in that state, so no public destination is refused); when a later read fails,
/// the last list stays. A failed read never ends a connection attempt: it is logged and tried again after the same time.
/// </summary>
/// <param name="time">The clock</param>
/// <param name="configuration">Tells whether Distill runs in a container (<c>DOTNET_RUNNING_IN_CONTAINER</c>, set by the base image)</param>
/// <param name="logger">Logs that the interfaces could not be read</param>
public sealed class NetworkInterfaceLocalAddressSource(
    TimeProvider time, IConfiguration configuration, ILogger<NetworkInterfaceLocalAddressSource> logger)
    : ILocalAddressSource
{
    private const int RefreshSeconds = 60;
    private const string ContainerKey = "DOTNET_RUNNING_IN_CONTAINER";
    private const string ContainerFlagAsNumber = "1";

    private static readonly LocalAddressSnapshot Unknown = new(new HashSet<IPAddress>(), [], false, DateTimeOffset.MinValue);

    private volatile LocalAddressSnapshot _snapshot = Unknown;

    public bool IsOwnAddress(IPAddress address) => IsOwn(Current(), address);

    public bool IsInterfaceAddress(IPAddress address) => IsInterface(Current(), address);

    private LocalAddressSnapshot Current()
    {
        var snapshot = _snapshot;
        var now = time.GetUtcNow();
        if (now - snapshot.ReadAt >= TimeSpan.FromSeconds(RefreshSeconds))
        {
            snapshot = Read(now) ?? snapshot with { ReadAt = now };
            _snapshot = snapshot;
        }

        return snapshot;
    }

    /// <summary>Whether the address counts as an own one by the given snapshot.</summary>
    /// <param name="snapshot">The own addresses as they were read</param>
    /// <param name="address">The address in question</param>
    internal static bool IsOwn(LocalAddressSnapshot snapshot, IPAddress address)
    {
        var normalised = PrivateDestinationRule.Normalise(address);
        return !snapshot.Known
            || snapshot.Addresses.Contains(normalised)
            || snapshot.ContainerNetworks.Any(network => network.Contains(normalised));
    }

    /// <summary>
    /// Whether the address is known to be on one of the own interfaces by the given snapshot: never while the interfaces were
    /// not read, and never for a neighbour in a container network.
    /// </summary>
    /// <param name="snapshot">The own addresses as they were read</param>
    /// <param name="address">The address in question</param>
    internal static bool IsInterface(LocalAddressSnapshot snapshot, IPAddress address) =>
        snapshot.Addresses.Contains(PrivateDestinationRule.Normalise(address));

    /// <summary>The snapshot of the given interface addresses with their prefix lengths.</summary>
    /// <param name="interfaces">The addresses of the own interfaces, each with the prefix length of its network</param>
    /// <param name="inContainer">Whether Distill runs in a container</param>
    /// <param name="readAt">When the addresses were read</param>
    internal static LocalAddressSnapshot SnapshotOf(
        IEnumerable<(IPAddress Address, int PrefixLength)> interfaces, bool inContainer, DateTimeOffset readAt)
    {
        var addresses = new HashSet<IPAddress>();
        var networks = new List<IPNetwork>();
        foreach (var (address, prefixLength) in interfaces)
        {
            var own = PrivateDestinationRule.Normalise(address);
            addresses.Add(own);
            if (inContainer
                && PrivateDestinationRule.Classify(own) == PrivateDestinationClass.Approvable
                && PrivateDestinationRule.TryParse(FormattableString.Invariant($"{own}/{prefixLength}"), out var network))
            {
                networks.Add(network);
            }
        }

        return new LocalAddressSnapshot(addresses, networks, true, readAt);
    }

    /// <summary>Whether the value of <c>DOTNET_RUNNING_IN_CONTAINER</c> says that Distill runs in a container.</summary>
    /// <param name="value">The configured value; the base image sets <c>true</c>, the runtime also reads <c>1</c></param>
    internal static bool InContainer(string? value) =>
        string.Equals(value?.Trim(), bool.TrueString, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value?.Trim(), ContainerFlagAsNumber, StringComparison.Ordinal);

    private LocalAddressSnapshot? Read(DateTimeOffset now)
    {
        try
        {
            var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                .SelectMany(network => network.GetIPProperties().UnicastAddresses)
                .Select(unicast => (unicast.Address, unicast.PrefixLength))
                .ToList();
            return SnapshotOf(interfaces, InContainer(configuration[ContainerKey]), now);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            logger.LogWarning("The network interfaces could not be read ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }
}
