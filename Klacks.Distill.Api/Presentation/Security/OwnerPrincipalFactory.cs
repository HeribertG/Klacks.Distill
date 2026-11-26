// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Builds the principal stored in the session cookie: the fixed owner name and the security stamp of the owner row.
/// </summary>
public static class OwnerPrincipalFactory
{
    public static ClaimsPrincipal Create(string securityStamp) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, SessionCookie.OwnerName), new Claim(SessionCookie.StampClaimType, securityStamp)],
            CookieAuthenticationDefaults.AuthenticationScheme));
}
