// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// The complete list of Mastodon paths Distill may call, four GET requests, all read-only. <see cref="AllowList"/> refuses any other
/// method, path or a host that is not in its normalised form before anything is sent; the guard tests keep every other path out of the
/// Mastodon source.
/// </summary>
internal static class MastodonApiPaths
{
    internal const string IdPlaceholder = "{id}";
    internal const string AppVerify = "api/v1/apps/verify_credentials";
    internal const string AccountVerify = "api/v1/accounts/verify_credentials";
    internal const string Notifications = "api/v1/notifications";
    internal const string NotificationTemplate = "api/v1/notifications/{id}";

    internal static readonly IReadOnlyList<string> Templates = [AppVerify, AccountVerify, Notifications, NotificationTemplate];

    internal static readonly ReadOnlyHttpAllowList AllowList = new(
        Templates.Select(template => new AllowedRoute(HttpMethod.Get, template)),
        new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal) { [IdPlaceholder] = MastodonId.IsId },
        IsNormalisedHost);

    internal static readonly IReadOnlySet<string> QueryKeys = new HashSet<string>(StringComparer.Ordinal)
    {
        MastodonApiConstants.TypesField,
        MastodonApiConstants.MinIdField,
        MastodonApiConstants.MaxIdField,
        MastodonApiConstants.LimitField,
    };

    internal static bool IsNormalisedHost(string host) =>
        string.Equals(NetworkHostRule.Normalize(host), host, StringComparison.Ordinal);

    internal static string NotificationPath(string notificationId) =>
        NotificationTemplate.Replace(IdPlaceholder, notificationId, StringComparison.Ordinal);
}
