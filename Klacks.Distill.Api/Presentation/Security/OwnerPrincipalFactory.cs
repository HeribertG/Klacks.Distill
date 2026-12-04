// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Builds the principal stored in the session cookie: the fixed owner name and the random id of the server-side session.
/// </summary>
public static class OwnerPrincipalFactory
{
    /// <param name="sessionToken">The plain session id; only its hash is stored on the server</param>
    public static ClaimsPrincipal Create(string sessionToken) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, SessionCookie.OwnerName), new Claim(SessionCookie.SessionIdClaimType, sessionToken)],
            CookieAuthenticationDefaults.AuthenticationScheme));
}
