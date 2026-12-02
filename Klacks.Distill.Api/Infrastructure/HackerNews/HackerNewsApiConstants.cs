// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// Fixed values of the Hacker News API as Distill uses it: the one host (a code constant, never stored, so no stored value can steer a
/// request), the HTTP limits (also as <see cref="ClientOptions"/>), the fixed generic user agent, the JSON property names, the item
/// types, the site label used as a subject and the route labels of the log lines.
/// </summary>
internal static class HackerNewsApiConstants
{
    internal const string HttpClientName = "HackerNews";
    internal const string Host = "hacker-news.firebaseio.com";
    internal const int HttpTimeoutSeconds = 30;
    internal const long MaxResponseBytes = 2L * 1024 * 1024;
    internal const int MaxJsonDepth = 16;
    internal const string UserAgent = "Klacks.Distill";
    internal const string SiteLabel = "Hacker News";

    internal const string CommentType = "comment";
    internal const string StoryType = "story";
    internal const string PollType = "poll";

    internal const string UserRoute = "user";
    internal const string ItemRoute = "item";
    internal const string InvalidUserLabel = "invalid-user";
    internal const string InvalidIdLabel = "invalid-id";

    internal const string IdProperty = "id";
    internal const string SubmittedProperty = "submitted";
    internal const string TypeProperty = "type";
    internal const string ByProperty = "by";
    internal const string TimeProperty = "time";
    internal const string TextProperty = "text";
    internal const string TitleProperty = "title";
    internal const string ParentProperty = "parent";
    internal const string KidsProperty = "kids";
    internal const string DeletedProperty = "deleted";
    internal const string DeadProperty = "dead";

    internal static readonly NetworkClientOptions ClientOptions =
        new(HttpTimeoutSeconds, MaxResponseBytes, MaxJsonDepth, UserAgent, null);
}
