// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Cookie events of the owner session: a missing or refused session is answered with a status code (401, 403) instead of a redirect,
/// and every cookie is checked against the owner row, so a reset owner or a changed password ends the session at once.
/// Resolved per request (<c>EventsType</c>), so the scoped repository can be injected.
/// </summary>
/// <param name="repository">Reads the current owner row</param>
public sealed class OwnerCookieEvents(IOwnerAccountRepository repository) : CookieAuthenticationEvents
{
    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var stamp = context.Principal?.FindFirstValue(SessionCookie.StampClaimType);
        var owner = await repository.FindAsync(context.HttpContext.RequestAborted);
        if (owner is not null && stamp is not null && StampsMatch(owner.SecurityStamp, stamp))
        {
            return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    private static bool StampsMatch(string stored, string presented) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(presented));
}
