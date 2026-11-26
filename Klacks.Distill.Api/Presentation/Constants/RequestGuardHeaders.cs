// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Header names and values the request guard checks. A state-changing request must carry <see cref="RequiredHeaderName"/>
/// with <see cref="RequiredHeaderValue"/>; a request whose <see cref="FetchSiteHeaderName"/> is <see cref="CrossSiteValue"/> is refused.
/// </summary>
public static class RequestGuardHeaders
{
    public const string RequiredHeaderName = "X-Distill-Request";
    public const string RequiredHeaderValue = "1";
    public const string FetchSiteHeaderName = "Sec-Fetch-Site";
    public const string CrossSiteValue = "cross-site";
}
