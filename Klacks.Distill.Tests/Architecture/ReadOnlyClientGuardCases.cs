// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.HackerNews;
using Klacks.Distill.Api.Infrastructure.Mastodon;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The one description of each read-only web-source client the guards check. The allowed templates are written out here, not read
/// from the client's own list, so a path added to the client fails the guards until it is added here too.
/// </summary>
internal static class ReadOnlyClientGuardCases
{
    internal static readonly ReadOnlyClientGuardCase Mastodon = new(
        "Mastodon",
        "Infrastructure/Mastodon/",
        "Mastodon",
        "MastodonApiClient.cs",
        "MastodonApiConstants.cs",
        "MastodonApiConstants.HttpClientName",
        ["api/v1/apps/verify_credentials", "api/v1/accounts/verify_credentials", "api/v1/notifications", "api/v1/notifications/{id}"],
        MastodonApiConstants.UserAgent);

    internal static readonly ReadOnlyClientGuardCase HackerNews = new(
        "HackerNews",
        "Infrastructure/HackerNews/",
        "HackerNews",
        "HackerNewsApiClient.cs",
        "HackerNewsApiConstants.cs",
        "HackerNewsApiConstants.HttpClientName",
        ["v0/user/{user}.json", "v0/item/{item}.json"],
        HackerNewsApiConstants.UserAgent);

    internal static IReadOnlyList<ReadOnlyClientGuardCase> All { get; } = [Mastodon, HackerNews];
}
