// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Registers the owner session: one cookie scheme (HttpOnly, SameSite=Strict, Secure when the request is https and always in the internet
/// mode, see <c>DeploymentSetup</c>; 14 days sliding),
/// protected by the application's Data Protection key ring, with <see cref="OwnerCookieEvents"/>. The cookie lifetime always follows
/// the real clock (<see cref="TimeProvider.System"/>), because the browser checks the cookie's expiry against the real clock too; a
/// test clock registered for the rest of the application never shifts it. Every endpoint without <c>[AllowAnonymous]</c> requires the owner
/// session (fallback policy).
/// </summary>
public static class SessionAuthenticationSetup
{
    public static IServiceCollection AddDistillSession(this IServiceCollection services)
    {
        services.AddScoped<OwnerCookieEvents>();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = SessionCookie.Name;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.Cookie.IsEssential = true;
                options.ExpireTimeSpan = TimeSpan.FromDays(SessionCookie.LifetimeDays);
                options.SlidingExpiration = true;
                options.EventsType = typeof(OwnerCookieEvents);
                options.TimeProvider = TimeProvider.System;
            });
        services.AddAuthorization(options => options.FallbackPolicy =
            new AuthorizationPolicyBuilder(CookieAuthenticationDefaults.AuthenticationScheme).RequireAuthenticatedUser().Build());
        return services;
    }
}
