// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Gives every request of the in-memory test server the same direct caller address before the application's pipeline runs, so a test
/// can play a reverse proxy (an address inside the trusted proxy network) or a plain client; the forwarded headers middleware of the
/// application then decides as it would behind a real proxy.
/// </summary>
/// <param name="peer">The address of the direct caller</param>
internal sealed class PeerAddressStartupFilter(IPAddress peer) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, following) =>
        {
            context.Connection.RemoteIpAddress = peer;
            return following(context);
        });
        next(app);
    };
}
