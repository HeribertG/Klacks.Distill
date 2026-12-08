// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Refuses the action with 403 and the problem title <see cref="AdministrationTexts.ProviderSettingsLockedTitle"/> while the IT lock on
/// the AI provider settings is on. Runs after authentication and authorization, so a request without a session still gets 401 first.
/// The answer carries no fresh-sign-in mark, so the UI never offers a step-up for it.
/// </summary>
/// <param name="options">The section <c>Distill:Administration</c></param>
public sealed class ProviderSettingsLockFilter(IOptions<AdministrationOptions> options) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (!options.Value.ProviderSettingsLocked)
        {
            return;
        }

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = AdministrationTexts.ProviderSettingsLockedTitle,
        })
        {
            StatusCode = StatusCodes.Status403Forbidden,
        };
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
