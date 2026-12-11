// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// Thrown when an outbound connection is refused because its host resolves to a private, loopback, link-local or reserved address,
/// or to a public address of the server's own interfaces. The message names the host only, never a resolved address.
/// </summary>
/// <param name="host">The host name of the refused connection</param>
public sealed class PrivateNetworkAccessBlockedException(string host)
    : Exception($"The connection to '{host}' was refused: it resolves to an address outbound provider requests may not reach.");
