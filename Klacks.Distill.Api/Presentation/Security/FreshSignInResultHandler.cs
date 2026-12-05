// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Marks the 403 of a stale session: when the authorization of a signed-in request failed on <see cref="FreshSignInRequirement"/>, the
/// answer carries <see cref="FreshSignInRequirement.ResponseHeaderName"/> = <see cref="FreshSignInRequirement.ResponseHeaderValue"/> (or
/// <see cref="FreshSignInRequirement.PasskeyHeaderValue"/> for the passkey-only requirement), so
/// the UI can tell it from every other 403 (request guard, origin check), which carry no body either, and offer the step-up. Everything
/// else is left to the framework's own handler.
/// </summary>
public sealed class FreshSignInResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden
            && authorizeResult.AuthorizationFailure?.FailedRequirements.OfType<FreshSignInRequirement>().FirstOrDefault() is { } failed)
        {
            context.Response.Headers[FreshSignInRequirement.ResponseHeaderName] = failed.HeaderValue;
        }

        return _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
