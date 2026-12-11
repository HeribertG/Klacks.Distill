// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Globalization;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// The proxy endpoints the server's own proxy configuration named for a request (environment variables or system settings, set by
/// whoever runs the server, never by a stored address). <see cref="PrivateDestinationGuardHandler"/> notes an endpoint when a
/// request goes through a proxy, and the connect guard opens the connection to a noted endpoint without the private-address check:
/// a company proxy usually has a private address, and it is the proxy, not Distill, that connects to the destination.
/// </summary>
public sealed class OperatorProxyEndpoints
{
    private readonly ConcurrentDictionary<string, byte> _endpoints = new(StringComparer.OrdinalIgnoreCase);

    public void Note(string host, int port) => _endpoints.TryAdd(Key(host, port), 0);

    public bool Contains(string host, int port) => _endpoints.ContainsKey(Key(host, port));

    private static string Key(string host, int port) => string.Create(CultureInfo.InvariantCulture, $"{host}:{port}");
}
