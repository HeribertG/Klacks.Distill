// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// The owner session cookie. No <c>__Host-</c> prefix: it requires the Secure flag, which plain http on loopback cannot carry.
/// </summary>
public static class SessionCookie
{
    public const string Name = "distill_session";
    public const int LifetimeDays = 14;
    public const string StampClaimType = "distill:stamp";
    public const string OwnerName = "owner";
}
