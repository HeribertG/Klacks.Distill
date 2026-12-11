// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Infrastructure.Security;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A fixed proxy configuration for tests, in place of the proxy environment variables of the machine that runs the tests.
/// </summary>
internal sealed class FixedOutboundProxySource(IWebProxy? proxy) : IOutboundProxySource
{
    public IWebProxy? Proxy => proxy;
}
