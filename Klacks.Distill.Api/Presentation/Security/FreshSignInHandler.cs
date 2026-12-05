// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Microsoft.AspNetCore.Authorization;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Meets <see cref="FreshSignInRequirement"/> when the request carries a validated session (<see cref="OwnerSessionFeature"/>) whose last
/// sign-in is fresh at the current time; for the passkey-only requirement, whose last passkey proof is fresh. Without a session, or with an older sign-in, the requirement stays unmet and the cookie scheme
/// answers 403 (a signed-in owner) or 401.
/// </summary>
/// <param name="time">The moment the freshness is taken at</param>
public sealed class FreshSignInHandler(TimeProvider time) : AuthorizationHandler<FreshSignInRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, FreshSignInRequirement requirement)
    {
        if (context.Resource is HttpContext httpContext
            && OwnerSessionFeature.Of(httpContext) is { } session
            && (requirement.PasskeyOnly ? session.PasskeyVerifiedUtc : session.AuthenticatedUtc) is { } proved
            && OwnerSession.IsFresh(proved, time.GetUtcNow().UtcDateTime))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
