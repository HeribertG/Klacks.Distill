// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Mcp;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Klacks.Distill.Api.Presentation.Middleware;

/// <summary>
/// Keeps web pages in the user's browser from changing data through the local API: every request that is not GET, HEAD or OPTIONS
/// needs the custom header (a browser sends a preflight for it, and the API answers no CORS headers), and a request the browser
/// marks as cross-site is refused. Refused requests get 403 with an empty body. Only a GET or HEAD outside <c>/api</c> (a UI page or
/// file; <c>//api/x</c> counts as below <c>/api</c>) is not checked: the UI must load on a top-level navigation from another site, for example a link in a mail. Every write is
/// checked on every path, so a path that routing might still send to a controller cannot skip the header rule. One exception: a POST
/// or DELETE on exactly <c>/mcp</c> (ordinal; <c>/MCP</c>, <c>/mcp/</c>, <c>//mcp</c> are not exempt) needs no custom header, because
/// MCP clients do not send it and must get 401 from the token check instead; cross-site stays 403 there, and an <c>Origin</c> header
/// that is not in <c>Distill:Mcp:AllowedOrigins</c> is 403. No handler acts on DELETE there: the MCP gate answers it with 405.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="mcpOptions">The section <c>Distill:Mcp</c>, for the allowed origins of the MCP exception</param>
public sealed class RequestGuardMiddleware(RequestDelegate next, IOptions<McpOptions> mcpOptions)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (IsUiRead(context.Request))
        {
            return next(context);
        }

        if (IsCrossSite(context.Request))
        {
            return Refuse(context);
        }

        if (IsMcpException(context.Request))
        {
            return McpOriginRule.IsRefused(context.Request, mcpOptions.Value.AllowedOrigins) ? Refuse(context) : next(context);
        }

        if (!IsReadOnly(context.Request) && !HasRequiredHeader(context.Request))
        {
            return Refuse(context);
        }

        return next(context);
    }

    private static Task Refuse(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private static bool IsUiRead(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && !ApiPaths.IsApiPath(request.Path);

    private static bool IsMcpException(HttpRequest request) =>
        McpRoutes.IsExactPath(request.Path) && (HttpMethods.IsPost(request.Method) || HttpMethods.IsDelete(request.Method));

    private static bool IsReadOnly(HttpRequest request) =>
        HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method);

    private static bool HasRequiredHeader(HttpRequest request) =>
        request.Headers.TryGetValue(RequestGuardHeaders.RequiredHeaderName, out var values)
        && values.Count == 1
        && string.Equals(values[0], RequestGuardHeaders.RequiredHeaderValue, StringComparison.Ordinal);

    private static bool IsCrossSite(HttpRequest request) =>
        request.Headers.TryGetValue(RequestGuardHeaders.FetchSiteHeaderName, out StringValues values)
        && values.Any(value => string.Equals(value?.Trim(), RequestGuardHeaders.CrossSiteValue, StringComparison.OrdinalIgnoreCase));
}
