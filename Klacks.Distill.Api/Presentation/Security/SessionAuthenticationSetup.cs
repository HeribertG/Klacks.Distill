// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Presentation.Constants;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Registers the owner session: one cookie scheme (HttpOnly, SameSite=Strict, Path=/, Secure when the request is https; in the internet
/// mode always Secure and named <c>__Host-distill_session</c>, see <c>DeploymentSetup</c>), protected by the application's Data
/// Protection key ring, with <see cref="OwnerCookieEvents"/>. The cookie carries only the random session id; the server-side session row
/// decides about idle time, absolute limit and revocation. The cookie itself is persistent for the absolute limit of
/// <see cref="OwnerSessionDefaults.AbsoluteDays"/> days and never slides. Its lifetime always follows the real clock
/// (<see cref="TimeProvider.System"/>), because the browser checks the cookie's expiry against the real clock too; a test clock
/// registered for the rest of the application never shifts it. Every endpoint without <c>[AllowAnonymous]</c> requires the owner session
/// (fallback policy). The policy <see cref="FreshSignInRequirement.PolicyName"/> guards the routes that need a fresh sign-in, and its
/// 403 is marked by <see cref="FreshSignInResultHandler"/>.
/// </summary>
public static class SessionAuthenticationSetup
{
    public static IServiceCollection AddDistillSession(this IServiceCollection services)
    {
        services.AddScoped<OwnerCookieEvents>();
        services.AddScoped<OwnerSessionValidator>();
        services.AddScoped<OwnerSessionIssuer>();
        services.AddSingleton<IAuthorizationHandler, FreshSignInHandler>();
        services.AddSingleton<IAuthorizationHandler, UnrestrictedSessionHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, FreshSignInResultHandler>();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = SessionCookie.Name;
                options.Cookie.Path = SessionCookie.Path;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.Cookie.IsEssential = true;
                options.ExpireTimeSpan = TimeSpan.FromDays(OwnerSessionDefaults.AbsoluteDays);
                options.SlidingExpiration = false;
                options.EventsType = typeof(OwnerCookieEvents);
                options.TimeProvider = TimeProvider.System;
            });
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy =
                new AuthorizationPolicyBuilder(CookieAuthenticationDefaults.AuthenticationScheme).RequireAuthenticatedUser().Build();
            options.AddPolicy(
                FreshSignInRequirement.PolicyName,
                policy => policy
                    .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .AddRequirements(new FreshSignInRequirement()));
            options.AddPolicy(
                FreshSignInRequirement.PasskeyPolicyName,
                policy => policy
                    .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .AddRequirements(new FreshSignInRequirement(passkeyOnly: true), new UnrestrictedSessionRequirement()));
            options.AddPolicy(
                UnrestrictedSessionRequirement.PolicyName,
                policy => policy
                    .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .AddRequirements(new FreshSignInRequirement(), new UnrestrictedSessionRequirement()));
            options.AddPolicy(
                UnrestrictedSessionRequirement.SessionPolicyName,
                policy => policy
                    .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .AddRequirements(new UnrestrictedSessionRequirement()));
        });
        return services;
    }
}
