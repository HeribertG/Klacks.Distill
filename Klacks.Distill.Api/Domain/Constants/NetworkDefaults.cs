// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// Values shared by every network source that connects to a host the owner typed (Mastodon, Discourse).
/// <see cref="HttpsPort"/> is the one port such an account is stored with: the host is always reached over TLS on the default port.
/// </summary>
public static class NetworkDefaults
{
    public const int HttpsPort = 443;
}
