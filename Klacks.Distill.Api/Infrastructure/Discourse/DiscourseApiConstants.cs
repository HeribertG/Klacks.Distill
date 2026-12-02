// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// Fixed values of the Discourse read API as Distill uses it: the HTTP limits (also as <see cref="ClientOptions"/>), the fixed generic
/// user agent, the key header, the query field names and their fixed values, the JSON property names, the 403 error type that names
/// a refused key and the route labels of the log lines. The forum host is never a constant: it is the owner's own and always comes
/// from the stored account.
/// </summary>
internal static class DiscourseApiConstants
{
    internal const string HttpClientName = "Discourse";
    internal const string UserAgent = "Klacks.Distill";
    internal const string KeyHeader = "User-Api-Key";
    internal const int HttpTimeoutSeconds = 30;
    internal const long MaxResponseBytes = 2L * 1024 * 1024;
    internal const int MaxJsonDepth = 16;
    internal const string ErrorTypeProperty = "error_type";
    internal const string InvalidAccess = "invalid_access";

    internal const string MeRoute = "me";
    internal const string ListRoute = "list";
    internal const string PostRoute = "post";
    internal const string InvalidHostLabel = "invalid-host";
    internal const string InvalidKeyLabel = "invalid-key";
    internal const string InvalidIdLabel = "invalid-id";
    internal const string InvalidPageLabel = "invalid-page";

    internal const string FilterByTypesField = "filter_by_types";
    internal const string LimitField = "limit";
    internal const string OffsetField = "offset";
    internal const string SilentField = "silent";
    internal const string SilentValue = "true";

    internal const string CurrentUserProperty = "current_user";
    internal const string IdProperty = "id";
    internal const string UserNameProperty = "username";
    internal const string NotificationsProperty = "notifications";
    internal const string NotificationTypeProperty = "notification_type";
    internal const string CreatedAtProperty = "created_at";
    internal const string DataProperty = "data";
    internal const string OriginalPostIdProperty = "original_post_id";
    internal const string OriginalUserNameProperty = "original_username";
    internal const string TopicTitleProperty = "topic_title";
    internal const string RawProperty = "raw";
    internal const string DeletedAtProperty = "deleted_at";

    internal static readonly NetworkClientOptions ClientOptions =
        new(HttpTimeoutSeconds, MaxResponseBytes, MaxJsonDepth, UserAgent, null, ErrorTypeProperty);
}
