// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Presentation.Constants;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>
/// Writes and takes the cookie <see cref="PasskeyCookie.Name"/> that binds a passkey ceremony to the browser that started it: HttpOnly,
/// Secure, <c>SameSite=Strict</c>, path <see cref="PasskeyCookie.Path"/>, no domain, as long as the ceremony lives. Taking it reads the
/// id and deletes the cookie in the same answer, so it is sent once.
/// </summary>
public static class PasskeyCeremonyCookie
{
    /// <param name="response">The answer that carries the options of the ceremony</param>
    /// <param name="ceremony">The started ceremony</param>
    public static void Append(HttpResponse response, StartedPasskeyCeremony ceremony) =>
        response.Cookies.Append(PasskeyCookie.Name, ceremony.CeremonyId, Options(TimeSpan.FromMinutes(PasskeyDefaults.CeremonyMinutes)));

    /// <param name="context">The request with the browser's answer</param>
    /// <returns>The ceremony id, or null when the request carried none</returns>
    public static string? Take(HttpContext context)
    {
        var id = context.Request.Cookies[PasskeyCookie.Name];
        context.Response.Cookies.Delete(PasskeyCookie.Name, Options(null));
        return id;
    }

    private static CookieOptions Options(TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = PasskeyCookie.Path,
        IsEssential = true,
        MaxAge = maxAge,
    };
}
