// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Holds the approved private destinations for the whole process, so the connect guard can ask at every connection without a
/// database call. The list is loaded at the start; a change runs alone (<see cref="ChangeAsync{T}"/>),
/// takes the stored entries as it reads them, and replaces the held list with what it wrote. An address is
/// approved when the rule allows approving it at all (<see cref="PrivateDestinationRule"/>, so a service address inside an approved
/// network stays refused) and an entry contains it for the port. An address of the server itself (loopback or one of its own
/// network interfaces) is covered only by an entry for that single address that names the port, so approving a whole network,
/// with or without a port, never opens the server's own services. A public address of an own interface is treated the same way:
/// a connection to it stays on the server.
/// </summary>
/// <param name="local">Tells which addresses belong to the server itself</param>
public sealed class ApprovedPrivateDestinations(ILocalAddressSource local) : IPrivateDestinationApprovals
{
    private readonly SemaphoreSlim _changes = new(1, 1);
    private volatile ApprovedNetwork[] _entries = [];

    /// <summary>
    /// Runs one change of the list at a time (read the stored entries, check, write the row, replace the held list), so two
    /// changes that arrive together cannot leave an entry in the held list that the other one removed.
    /// </summary>
    /// <param name="change">The change</param>
    /// <param name="cancellationToken">Ends the wait for an earlier change</param>
    public async Task<T> ChangeAsync<T>(Func<Task<T>> change, CancellationToken cancellationToken)
    {
        await _changes.WaitAsync(cancellationToken);
        try
        {
            return await change();
        }
        finally
        {
            _changes.Release();
        }
    }

    /// <summary> Replaces the held list. </summary>
    /// <param name="rows">The stored entries; a row whose network cannot be read is left out</param>
    public void Replace(IEnumerable<ApprovedPrivateDestination> rows) =>
        _entries =
        [
            .. rows.Select(row => PrivateDestinationRule.TryParse(row.Network, out var network)
                    ? new ApprovedNetwork(network, row.Port)
                    : (ApprovedNetwork?)null)
                .OfType<ApprovedNetwork>(),
        ];

    public bool IsApproved(IPAddress address, int port)
    {
        address = PrivateDestinationRule.Normalise(address);
        var destinationClass = PrivateDestinationRule.Classify(address);
        var ownPublic = destinationClass == PrivateDestinationClass.NotPrivate && local.IsInterfaceAddress(address);
        if (!ownPublic && destinationClass is not (PrivateDestinationClass.Approvable or PrivateDestinationClass.ApprovableWithPort))
        {
            return false;
        }

        var needsPort = ownPublic || destinationClass == PrivateDestinationClass.ApprovableWithPort || local.IsOwnAddress(address);
        foreach (var entry in _entries)
        {
            if (entry.Network.Contains(address) && (needsPort ? Names(entry, port) : entry.Port is null || entry.Port == port))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsOwnPublicAddress(IPAddress address)
    {
        address = PrivateDestinationRule.Normalise(address);
        return PrivateDestinationRule.Classify(address) == PrivateDestinationClass.NotPrivate && local.IsInterfaceAddress(address);
    }

    private static bool Names(ApprovedNetwork entry, int port) =>
        entry.Port == port && PrivateDestinationRule.IsSingleAddress(entry.Network);

    /// <summary>
    /// The class of an entry before it is stored: the class of the rule, a single address of the server itself (also a public
    /// one of its own interfaces) needs a port like loopback, and a network whose first and last address both belong to the server itself cannot be approved (it would be
    /// stored and open nothing, because a network entry never covers an own address).
    /// </summary>
    /// <param name="network">The network of the entry</param>
    public PrivateDestinationClass ClassOf(IPNetwork network)
    {
        var destinationClass = PrivateDestinationRule.Classify(network);
        if (destinationClass == PrivateDestinationClass.NotPrivate)
        {
            return PrivateDestinationRule.IsSingleAddress(network) && local.IsInterfaceAddress(network.BaseAddress)
                ? PrivateDestinationClass.ApprovableWithPort
                : destinationClass;
        }

        if (destinationClass != PrivateDestinationClass.Approvable || !local.IsOwnAddress(network.BaseAddress))
        {
            return destinationClass;
        }

        if (PrivateDestinationRule.IsSingleAddress(network))
        {
            return PrivateDestinationClass.ApprovableWithPort;
        }

        return local.IsOwnAddress(PrivateDestinationRule.LastAddress(network)) ? PrivateDestinationClass.NeverApprovable : destinationClass;
    }
}
