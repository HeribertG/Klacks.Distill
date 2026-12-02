// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// Fixed values of the Mastodon API as Distill uses it: the HTTP limits (also as <see cref="ClientOptions"/>), the fixed generic user agent, the header and query field
/// names, the JSON property names, the route labels of the log lines and the one notification type that is ever kept. The instance
/// host is never a constant: it is the owner's own and always comes from the stored account.
/// </summary>
internal static class MastodonApiConstants
{
    internal const string HttpClientName = "Mastodon";
    internal const int HttpTimeoutSeconds = 30;
    internal const long MaxResponseBytes = 2L * 1024 * 1024;
    internal const int DefaultRetryAfterSeconds = 300;
    internal const string BearerScheme = "Bearer";
    internal const string UserAgent = "Klacks.Distill";

    internal const string AddressedType = "mention";
    internal const string DirectVisibility = "direct";

    internal const string AppRoute = "app";
    internal const string MeRoute = "me";
    internal const string ListRoute = "list";
    internal const string OneRoute = "one";
    internal const string InvalidHostLabel = "invalid-host";
    internal const string InvalidTokenLabel = "invalid-token";
    internal const string InvalidIdLabel = "invalid-id";
    internal const string ScopesNotProvableLabel = "scopes-not-provable";

    internal const string RemainingHeader = "X-RateLimit-Remaining";

    internal const string TypesField = "types[]";
    internal const string MinIdField = "min_id";
    internal const string MaxIdField = "max_id";
    internal const string LimitField = "limit";

    internal const string IdProperty = "id";
    internal const string TypeProperty = "type";
    internal const string CreatedAtProperty = "created_at";
    internal const string AccountProperty = "account";
    internal const string StatusProperty = "status";
    internal const string AcctProperty = "acct";
    internal const string DisplayNameProperty = "display_name";
    internal const string BotProperty = "bot";
    internal const string VisibilityProperty = "visibility";
    internal const string ContentProperty = "content";
    internal const string SpoilerTextProperty = "spoiler_text";
    internal const string InReplyToAccountIdProperty = "in_reply_to_account_id";
    internal const string ScopesProperty = "scopes";

    internal static readonly NetworkClientOptions ClientOptions =
        new(HttpTimeoutSeconds, MaxResponseBytes, MastodonDefaults.MaxJsonDepth, UserAgent, RemainingHeader);
}
