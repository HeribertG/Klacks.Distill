// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Values of the security headers on every response. The CSP allows inline styles because Angular writes component styles inline;
/// scripts only from the own origin, no inline scripts, no eval. The permissions policy lets the page use the microphone (speech input)
/// and switches the camera and the location off.
/// </summary>
public static class SecurityHeaderValues
{
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; " +
        "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    public const string ContentTypeOptions = "nosniff";
    public const string FrameOptions = "DENY";
    public const string ReferrerPolicyHeaderName = "Referrer-Policy";
    public const string ReferrerPolicy = "no-referrer";
    public const string PermissionsPolicyHeaderName = "Permissions-Policy";
    public const string PermissionsPolicy = "microphone=(self), camera=(), geolocation=()";
    public const string ApiCacheControl = "no-store";
}
