// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authorization;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Meets <see cref="UnrestrictedSessionRequirement"/> when the request carries a validated session (<see cref="OwnerSessionFeature"/>)
/// that is not restricted to the recovery way. Without a session the requirement stays unmet.
/// </summary>
public sealed class UnrestrictedSessionHandler : AuthorizationHandler<UnrestrictedSessionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, UnrestrictedSessionRequirement requirement)
    {
        if (context.Resource is HttpContext httpContext
            && OwnerSessionFeature.Of(httpContext) is { RecoveryRestricted: false })
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
