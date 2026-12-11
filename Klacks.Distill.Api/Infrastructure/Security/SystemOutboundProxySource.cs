// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// The server's own proxy configuration: the proxy environment variables of the service (HTTP_PROXY, HTTPS_PROXY, ALL_PROXY,
/// NO_PROXY), on Windows the system proxy settings. It is what an HTTP client uses when nothing else is set.
/// </summary>
public sealed class SystemOutboundProxySource : IOutboundProxySource
{
    public IWebProxy? Proxy => HttpClient.DefaultProxy;
}
