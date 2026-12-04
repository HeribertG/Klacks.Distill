// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Presentation.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// The gate in front of the MCP endpoint, placed after the request guard and before the UI files and the sign-in. It acts on a request
/// whose endpoint carries <see cref="DistillMcpEndpointMetadata"/> or whose path is an MCP path (<see cref="McpRoutes.IsMcpPath"/>), and
/// answers with an empty body: a foreign <c>Origin</c> is 403; MCP in the internet mode (until its OAuth sign-in exists), forbidden by
/// the configuration or switched off is 404 for every
/// method and every token; any method but POST is 405 with <c>Allow: POST</c> (so GET never reaches the UI fallback); a body over
/// <see cref="McpDefaults.MaxRequestBodyBytes"/> is 413, by its length or, for a body without a length, by reading it into memory up to
/// the limit. A POST that routing sent to another endpoint (its 415 endpoint for a body that is not JSON, which sits behind the cookie
/// fallback) is answered here with the token scheme instead: 401 with the bearer challenge (counted by the failure throttle) without a
/// valid token, 415 with one; the session cookie plays no part. Every response of such a request carries <c>Cache-Control: no-store</c>. The switch is read from the database on every
/// request, so turning it off takes effect at once.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="options">The section <c>Distill:Mcp</c> (hard switch and allowed origins)</param>
/// <param name="deployment">The section <c>Distill:Deployment</c>; the internet mode switches MCP off for good</param>
public sealed class McpGateMiddleware(RequestDelegate next, IOptions<McpOptions> options, IOptions<DeploymentOptions> deployment)
{
    public async Task InvokeAsync(HttpContext context, IMcpSettingsReader settings)
    {
        if (!IsMcpRequest(context))
        {
            await next(context);
            return;
        }

        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = McpRoutes.NoStore;
            return Task.CompletedTask;
        });

        if (McpOriginRule.IsRefused(context.Request, options.Value.AllowedOrigins))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (deployment.Value.IsInternet || !options.Value.Allowed || !await settings.IsEnabledAsync(context.RequestAborted))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (!HttpMethods.IsPost(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            context.Response.Headers[HeaderNames.Allow] = HttpMethods.Post;
            return;
        }

        if (!await BodyFitsAsync(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return;
        }

        if (IsRoutedAwayFromTheEndpoint(context))
        {
            await AnswerWithoutTheEndpointAsync(context);
            return;
        }

        await next(context);
    }

    private static bool IsRoutedAwayFromTheEndpoint(HttpContext context) =>
        context.GetEndpoint() is { } endpoint && endpoint.Metadata.GetMetadata<DistillMcpEndpointMetadata>() is null;

    private static async Task AnswerWithoutTheEndpointAsync(HttpContext context)
    {
        var result = await context.AuthenticateAsync(McpClaimTypes.Scheme);
        if (!result.Succeeded)
        {
            await context.ChallengeAsync(McpClaimTypes.Scheme);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
    }

    private static bool IsMcpRequest(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<DistillMcpEndpointMetadata>() is not null || McpRoutes.IsMcpPath(context.Request.Path);

    private static async Task<bool> BodyFitsAsync(HttpRequest request)
    {
        if (request.ContentLength is { } length)
        {
            return length <= McpDefaults.MaxRequestBodyBytes;
        }

        var body = await BoundedBodyReader.ReadAsync(request.Body, McpDefaults.MaxRequestBodyBytes, request.HttpContext.RequestAborted);
        if (body is null)
        {
            return false;
        }

        request.Body = new MemoryStream(body, writable: false);
        request.ContentLength = body.Length;
        return true;
    }
}
