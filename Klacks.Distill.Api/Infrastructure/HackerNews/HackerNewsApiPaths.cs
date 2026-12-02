// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// The complete list of Hacker News paths Distill may call: two GET requests, a user record and an item, on the one fixed host and
/// without any query. <see cref="AllowList"/> refuses any other method, path, query or host before anything is sent; the user name
/// must pass <see cref="HackerNewsUserName"/> and the item id <see cref="HackerNewsId"/>, each followed by the literal suffix
/// <c>.json</c>.
/// </summary>
internal static class HackerNewsApiPaths
{
    internal const string UserPlaceholder = "{user}";
    internal const string ItemPlaceholder = "{item}";
    internal const string UserTemplate = "v0/user/{user}.json";
    internal const string ItemTemplate = "v0/item/{item}.json";

    internal static readonly IReadOnlyList<string> Templates = [UserTemplate, ItemTemplate];

    internal static readonly ReadOnlyHttpAllowList AllowList = new(
        Templates.Select(template => new AllowedRoute(HttpMethod.Get, template)),
        new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal)
        {
            [UserPlaceholder] = HackerNewsUserName.IsUserName,
            [ItemPlaceholder] = HackerNewsId.IsItemId,
        },
        host => string.Equals(host, HackerNewsApiConstants.Host, StringComparison.Ordinal));

    internal static readonly IReadOnlySet<string> QueryKeys = new HashSet<string>(StringComparer.Ordinal);

    internal static string UserPath(string userName) => UserTemplate.Replace(UserPlaceholder, userName, StringComparison.Ordinal);

    internal static string ItemPath(string itemId) => ItemTemplate.Replace(ItemPlaceholder, itemId, StringComparison.Ordinal);
}
