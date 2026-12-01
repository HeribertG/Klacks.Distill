// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// The complete list of Mastodon paths Distill may call, four GET requests, all read-only. <see cref="AllowList"/> refuses any other
/// method or path before anything is sent; the guard tests keep every other path out of the Mastodon source.
/// </summary>
internal static class MastodonApiPaths
{
    internal const string AppVerify = "api/v1/apps/verify_credentials";
    internal const string AccountVerify = "api/v1/accounts/verify_credentials";
    internal const string Notifications = "api/v1/notifications";
    internal const string NotificationTemplate = "api/v1/notifications/{id}";

    private const string IdPlaceholder = "{id}";

    internal static readonly IReadOnlyList<string> Templates = [AppVerify, AccountVerify, Notifications, NotificationTemplate];

    internal static readonly ReadOnlyHttpAllowList AllowList = new(Templates, MastodonId.IsId);

    internal static readonly IReadOnlySet<string> QueryKeys = new HashSet<string>(StringComparer.Ordinal)
    {
        MastodonApiConstants.TypesField,
        MastodonApiConstants.MinIdField,
        MastodonApiConstants.MaxIdField,
        MastodonApiConstants.LimitField,
    };

    internal static string NotificationPath(string notificationId) =>
        NotificationTemplate.Replace(IdPlaceholder, notificationId, StringComparison.Ordinal);
}
