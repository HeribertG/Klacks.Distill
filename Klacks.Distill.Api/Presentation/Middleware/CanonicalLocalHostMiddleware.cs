// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Middleware;

/// <summary>
/// Keeps Distill on this computer under one browser origin: a request for the host name <c>localhost</c> (any case, any port) is
/// answered with 308 (permanent, the method is kept) to the same path base, path and query on <see cref="CanonicalLocalAddress"/>,
/// and goes no further. The scheme, host and port of the target come from the listening address alone, never from the request, so the
/// target always stays on this computer; every character of the query outside printable ASCII is percent-encoded (the path is
/// encoded by <see cref="PathString.ToUriComponent()"/>), so the header can always be written. The answer carries <c>no-store</c>: a
/// browser never remembers the redirect, so a later change of the listening address is not shadowed by it. Without a canonical address (internet mode, no loopback listener, a dynamic port, a listener
/// named <c>localhost</c>) every request passes unchanged. Runs after the host filtering, which still refuses every other host name.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="deployment">The section <c>Distill:Deployment</c> with the listening URLs</param>
/// <param name="hostFiltering">The host names the host filtering accepts</param>
public sealed class CanonicalLocalHostMiddleware(
    RequestDelegate next, IOptions<DeploymentOptions> deployment, IOptions<HostFilteringOptions> hostFiltering)
{
    private const string RootPath = "/";
    private const char FirstPrintableAscii = '!';
    private const char LastPrintableAscii = '~';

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
        context.Response.Headers.CacheControl = CacheControlHeaderValue.NoStoreString;
        context.Response.Headers.Location =
            _canonicalAddress + (path.Length == 0 ? RootPath : path) + EscapeOutsidePrintableAscii(request.QueryString.ToUriComponent());
        return Task.CompletedTask;
    }

    private static string EscapeOutsidePrintableAscii(string value)
    {
        var escaped = new StringBuilder(value.Length);
        foreach (var rune in value.EnumerateRunes())
        {
            var text = rune.ToString();
            escaped.Append(rune.Value is >= FirstPrintableAscii and <= LastPrintableAscii ? text : Uri.EscapeDataString(text));
        }

        return escaped.ToString();
    }
}
