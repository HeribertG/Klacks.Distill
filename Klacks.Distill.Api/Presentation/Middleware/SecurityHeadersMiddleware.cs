// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Middleware;

/// <summary>
/// Adds the security headers (and the permissions policy: microphone for the own origin only, camera and location off) to every
/// response just before it starts (so error pages, refusals and files carry them too), and forbids
/// caching of every API answer, because notes and settings are private: an API answer gets <c>Cache-Control: no-store</c>, unless the
/// endpoint already set a value that holds <c>no-store</c> itself (the profile picture's <c>private, no-store</c>); a value without
/// <c>no-store</c> is always replaced. Runs first in the pipeline, so the headers are set once.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = SecurityHeaderValues.ContentSecurityPolicy;
            headers.XContentTypeOptions = SecurityHeaderValues.ContentTypeOptions;
            headers.XFrameOptions = SecurityHeaderValues.FrameOptions;
            headers[SecurityHeaderValues.ReferrerPolicyHeaderName] = SecurityHeaderValues.ReferrerPolicy;
            headers[SecurityHeaderValues.PermissionsPolicyHeaderName] = SecurityHeaderValues.PermissionsPolicy;
            if (ApiPaths.IsApiPath(context.Request.Path) && !ForbidsStoring(headers.CacheControl))
            {
                headers.CacheControl = SecurityHeaderValues.ApiCacheControl;
            }

            return Task.CompletedTask;
        });

        return next(context);
    }

    private static bool ForbidsStoring(StringValues cacheControl) =>
        CacheControlHeaderValue.TryParse(cacheControl.ToString(), out var parsed) && parsed.NoStore;
}
