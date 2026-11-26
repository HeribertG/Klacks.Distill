// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.Extensions.Primitives;

namespace Klacks.Distill.Api.Presentation.Middleware;

/// <summary>
/// Keeps web pages in the user's browser from changing data through the local API: every request that is not GET, HEAD or OPTIONS
/// needs the custom header (a browser sends a preflight for it, and the API answers no CORS headers), and a request the browser
/// marks as cross-site is refused. Refused requests get 403 with an empty body.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
public sealed class RequestGuardMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (IsCrossSite(context.Request) || (!IsReadOnly(context.Request) && !HasRequiredHeader(context.Request)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        return next(context);
    }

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
