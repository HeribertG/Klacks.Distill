// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Writes the persistent session cookie of a new owner session (password, setup or passkey sign-in), so every sign-in route sets the
/// same cookie the same way.
/// </summary>
public static class OwnerCookieSignIn
{
    /// <param name="context">The request that opened the session</param>
    /// <param name="sessionToken">The token of the new session; the cookie carries it, the database only its hash</param>
    public static Task SignInOwnerAsync(this HttpContext context, string sessionToken) =>
        context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            OwnerPrincipalFactory.Create(sessionToken),
            new AuthenticationProperties { IsPersistent = true });
}
