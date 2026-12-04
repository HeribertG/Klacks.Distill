// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// The owner session cookie. The local mode keeps the name <see cref="Name"/> without the <c>__Host-</c> prefix, because the prefix
/// requires the Secure flag, which plain http on loopback cannot carry; the internet mode uses <see cref="InternetName"/> (always Secure,
/// <see cref="Path"/>, no domain). The cookie carries only the random session id as the claim <see cref="SessionIdClaimType"/>; the
/// server-side session row decides about its validity.
/// </summary>
public static class SessionCookie
{
    public const string Name = "distill_session";
    public const string InternetName = "__Host-distill_session";
    public const string Path = "/";
    public const string SessionIdClaimType = "distill:sid";
    public const string OwnerName = "owner";
}
