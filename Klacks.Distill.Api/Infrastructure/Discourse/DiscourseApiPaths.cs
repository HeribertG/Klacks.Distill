// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// The complete list of Discourse paths Distill may read: three GET requests (the own user, the notification list, one post), all
/// read-only. The notification list carries its own <see cref="QueryRule"/>: <c>filter_by_types</c> with exactly the four addressed
/// types, <c>limit</c> of one page and <c>silent=true</c> are required, <c>offset</c> may be one of the page starts, and every other key
/// (<c>recent</c>, <c>username</c>, <c>filter</c>, a key in the address) or a repeated key is refused before anything is sent. The other
/// two routes carry no query at all (<see cref="NoQueryKeys"/>). The post id must pass <see cref="DiscourseId"/>; the host must be in
/// its normalised form.
/// </summary>
internal static class DiscourseApiPaths
{
    internal const string PostPlaceholder = "{post}";
    internal const string Me = "session/current.json";
    internal const string Notifications = "notifications.json";
    internal const string PostTemplate = "posts/{post}.json";

    internal static readonly IReadOnlyList<string> Templates = [Me, Notifications, PostTemplate];

    internal static readonly string PageSizeText = DiscourseDefaults.PageSize.ToString(CultureInfo.InvariantCulture);

    internal static readonly IReadOnlyList<string> PageOffsets = Enumerable.Range(0, DiscourseDefaults.MaxListPages)
        .Select(page => (page * DiscourseDefaults.PageSize).ToString(CultureInfo.InvariantCulture))
        .ToList();

    internal static readonly QueryRule NotificationQuery = new(
        new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal)
        {
            [DiscourseApiConstants.FilterByTypesField] = value => value == DiscourseNotificationTypes.FilterValue,
            [DiscourseApiConstants.LimitField] = value => value == PageSizeText,
            [DiscourseApiConstants.OffsetField] = value => PageOffsets.Contains(value),
            [DiscourseApiConstants.SilentField] = value => value == DiscourseApiConstants.SilentValue,
        },
        new HashSet<string>(StringComparer.Ordinal)
        {
            DiscourseApiConstants.FilterByTypesField, DiscourseApiConstants.LimitField, DiscourseApiConstants.SilentField,
        });

    internal static readonly ReadOnlyHttpAllowList AllowList = new(
        [
            new AllowedRoute(HttpMethod.Get, Me),
            new AllowedRoute(HttpMethod.Get, Notifications, NotificationQuery),
            new AllowedRoute(HttpMethod.Get, PostTemplate),
        ],
        new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal) { [PostPlaceholder] = DiscourseId.IsId },
        MastodonApiPaths.IsNormalisedHost);

    internal static readonly IReadOnlySet<string> NoQueryKeys = new HashSet<string>(StringComparer.Ordinal);

    internal static string PostPath(string postId) => PostTemplate.Replace(PostPlaceholder, postId, StringComparison.Ordinal);

    internal static string OffsetOf(int page) => PageOffsets[page];
}
