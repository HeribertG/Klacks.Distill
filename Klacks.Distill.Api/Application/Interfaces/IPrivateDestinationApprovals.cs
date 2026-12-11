// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// What the connect guard asks before it opens a connection to an address in a private range or to a public address of the
/// server itself.
/// </summary>
public interface IPrivateDestinationApprovals
{
    /// <summary>True when the owner approved this address for this port.</summary>
    bool IsApproved(IPAddress address, int port);

    /// <summary>
    /// True when the address is a public address of one of the server's own network interfaces. A connection to it stays on
    /// the server, so it needs an approval like a private address.
    /// </summary>
    bool IsOwnPublicAddress(IPAddress address);
}
