// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// The proxy configuration the AI clients of the internet mode follow.
/// </summary>
public interface IOutboundProxySource
{
    /// <summary>The proxy that decides, per destination, whether a request goes through a proxy; null for no proxy at all.</summary>
    IWebProxy? Proxy { get; }
}
