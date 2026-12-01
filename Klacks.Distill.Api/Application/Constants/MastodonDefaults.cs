// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Bounds of one Mastodon pass: <see cref="PageLimit"/> is the documented default page size of the notification list,
/// <see cref="MaxPagesPerPass"/> and <see cref="MaxNewMessagesPerPass"/> cap one pass, <see cref="MaxBodyChars"/> cuts a plain text,
/// <see cref="MaxHtmlChars"/> cuts the status HTML before it is parsed, <see cref="MaxJsonDepth"/> bounds the JSON an answer may
/// nest, <see cref="MaxSenderNameChars"/> caps a display name, and <see cref="ProbeLimit"/> is the page size of a connection probe. When a page is too large or too deeply nested the same
/// request is repeated with the page sizes of <see cref="TooLargeRetryLimits"/> in that order.
/// <see cref="HttpsPort"/> is the one port a Mastodon account is stored with (the instance is always reached over TLS) and
/// <see cref="MaxInstanceInputChars"/> is the longest instance text the owner may paste (a host or an https address).
/// </summary>
public static class MastodonDefaults
{
    public const int PageLimit = 40;
    public const int MaxPagesPerPass = 3;
    public const int MaxNewMessagesPerPass = 50;
    public const int MaxBodyChars = 3000;
    public const int MaxHtmlChars = 20000;
    public const int MaxJsonDepth = 16;
    public const int MaxSenderNameChars = 80;
    public const int ProbeLimit = 1;
    public const int ReducedPageLimit = 10;
    public const int SingleItemPageLimit = 1;

    public static readonly IReadOnlyList<int> TooLargeRetryLimits = [ReducedPageLimit, SingleItemPageLimit];

    public const int HttpsPort = 443;
    public const int MaxInstanceInputChars = 300;
}
