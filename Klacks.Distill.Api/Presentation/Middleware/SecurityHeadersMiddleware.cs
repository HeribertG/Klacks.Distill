// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Constants;

namespace Klacks.Distill.Api.Presentation.Middleware;

/// <summary>
/// Adds the security headers to every response just before it starts (so error pages, refusals and files carry them too), and forbids
/// caching of every API answer, because notes and settings are private. Runs first in the pipeline, so the headers are set once.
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
            if (context.Request.Path.StartsWithSegments(ApiPaths.Prefix))
            {
                headers.CacheControl = SecurityHeaderValues.ApiCacheControl;
            }

            return Task.CompletedTask;
        });

        return next(context);
    }
}
