// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Marks the 403 of a stale session: when the authorization of a signed-in request failed on <see cref="FreshSignInRequirement"/>, the
/// answer carries <see cref="FreshSignInRequirement.ResponseHeaderName"/> = <see cref="FreshSignInRequirement.ResponseHeaderValue"/> (or
/// <see cref="FreshSignInRequirement.PasskeyHeaderValue"/> for the passkey-only requirement), so
/// the UI can tell it from every other 403 (request guard, origin check), which carry no body either, and offer the step-up. Everything
/// else is left to the framework's own handler. A request refused because its session is restricted to the recovery way carries
/// <see cref="UnrestrictedSessionRequirement.ResponseHeaderName"/> instead and never the fresh mark, since no step-up would help.
/// </summary>
public sealed class FreshSignInResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        var failedRequirements = authorizeResult.Forbidden ? authorizeResult.AuthorizationFailure?.FailedRequirements.ToList() : null;
        if (failedRequirements?.OfType<UnrestrictedSessionRequirement>().Any() == true)
        {
            context.Response.Headers[UnrestrictedSessionRequirement.ResponseHeaderName] = UnrestrictedSessionRequirement.ResponseHeaderValue;
        }
        else if (failedRequirements?.OfType<FreshSignInRequirement>().FirstOrDefault() is { } failed)
        {
            context.Response.Headers[FreshSignInRequirement.ResponseHeaderName] = failed.HeaderValue;
        }

        return _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
