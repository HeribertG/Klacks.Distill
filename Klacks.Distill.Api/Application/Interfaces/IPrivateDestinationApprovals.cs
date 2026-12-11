// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// What the connect guard asks before it opens a connection to an address in a private range.
/// </summary>
public interface IPrivateDestinationApprovals
{
    /// <summary>True when the owner approved this address for this port.</summary>
    bool IsApproved(IPAddress address, int port);
}
