// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Presentation.Middleware;

/// <summary>
/// Keeps Distill on this computer under one browser origin: a request for the host name <c>localhost</c> (any case, any port) is
/// answered with 308 (permanent, the method is kept) to the same path base, path and query on <see cref="CanonicalLocalAddress"/>,
/// and goes no further. The scheme, host and port of the target come from the listening address alone, never from the request, so the
/// target always stays on this computer. Without a canonical address (internet mode, no loopback listener, a dynamic port, a listener
/// named <c>localhost</c>) every request passes unchanged. Runs after the host filtering, which still refuses every other host name.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="deployment">The section <c>Distill:Deployment</c> with the listening URLs</param>
/// <param name="hostFiltering">The host names the host filtering accepts</param>
public sealed class CanonicalLocalHostMiddleware(
    RequestDelegate next, IOptions<DeploymentOptions> deployment, IOptions<HostFilteringOptions> hostFiltering)
{
    private const string RootPath = "/";

    private readonly string? _canonicalAddress = CanonicalLocalAddress.Of(deployment.Value, hostFiltering.Value.AllowedHosts);

    public Task InvokeAsync(HttpContext context)
    {
        if (_canonicalAddress is null || !CanonicalLocalAddress.IsForwardedHost(context.Request.Host.Host))
        {
            return next(context);
        }

        var request = context.Request;
        var path = request.PathBase.Add(request.Path).ToUriComponent();
        context.Response.StatusCode = StatusCodes.Status308PermanentRedirect;
        context.Response.Headers.Location = _canonicalAddress + (path.Length == 0 ? RootPath : path) + request.QueryString.ToUriComponent();
        return Task.CompletedTask;
    }
}
