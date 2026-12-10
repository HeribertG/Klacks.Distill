// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Fixed values of Slack's Web API as Distill uses it: the one host, the HTTP limits, form fields, JSON property names, the error codes
/// Distill knows and maps, the search query forms (assumptions T3 and T4 of the design) and the pacing. This is the only file that
/// names the Slack host.
/// </summary>
internal static class SlackApiConstants
{
    internal const string HttpClientName = "Slack";
    internal const string BaseAddress = "https://slack.com/api/";
    internal const int HttpTimeoutSeconds = 30;
    internal const long MaxResponseBytes = 8L * 1024 * 1024;
    internal const string BearerScheme = "Bearer";

    internal const int StandardSpacingMilliseconds = 1200;
    internal const int SearchSpacingMilliseconds = 3500;
    internal const int MaxRetryAfterWaitSeconds = 30;
    internal const int DefaultRetryAfterSeconds = 60;

    internal const string TypesField = "types";
    internal const string ExcludeArchivedField = "exclude_archived";
    internal const string LimitField = "limit";
    internal const string CursorField = "cursor";
    internal const string ChannelField = "channel";
    internal const string OldestField = "oldest";
    internal const string TsField = "ts";
    internal const string QueryField = "query";
    internal const string SortField = "sort";
    internal const string SortDirectionField = "sort_dir";
    internal const string CountField = "count";
    internal const string PageField = "page";
    internal const string UserField = "user";
    internal const string DirectConversationTypes = "im,mpim";
    internal const string TrueValue = "true";
    internal const string TimestampSort = "timestamp";
    internal const string AscendingSort = "asc";

    internal const string OkProperty = "ok";
    internal const string ErrorProperty = "error";
    internal const string UrlProperty = "url";
    internal const string TeamProperty = "team";
    internal const string UserProperty = "user";
    internal const string TeamIdProperty = "team_id";
    internal const string UserIdProperty = "user_id";
    internal const string ChannelsProperty = "channels";
    internal const string IdProperty = "id";
    internal const string IsImProperty = "is_im";
    internal const string IsMpimProperty = "is_mpim";
    internal const string MessagesProperty = "messages";
    internal const string TsProperty = "ts";
    internal const string TextProperty = "text";
    internal const string SubtypeProperty = "subtype";
    internal const string BotIdProperty = "bot_id";
    internal const string ThreadTsProperty = "thread_ts";
    internal const string ReplyCountProperty = "reply_count";
    internal const string HasMoreProperty = "has_more";
    internal const string ResponseMetadataProperty = "response_metadata";
    internal const string NextCursorProperty = "next_cursor";
    internal const string MatchesProperty = "matches";
    internal const string ChannelProperty = "channel";
    internal const string NameProperty = "name";
    internal const string PagingProperty = "paging";
    internal const string PagesProperty = "pages";
    internal const string PageProperty = "page";
    internal const string ProfileProperty = "profile";
    internal const string DisplayNameProperty = "display_name";
    internal const string RealNameProperty = "real_name";
    internal const string IsBotProperty = "is_bot";
    internal const string FilesProperty = "files";
    internal const string MimeTypeProperty = "mimetype";
    internal const string BotProfileProperty = "bot_profile";
    internal const string UsernameProperty = "username";
    internal const string LastReadProperty = "last_read";

    internal const string InvalidAuthError = "invalid_auth";
    internal const string TokenRevokedError = "token_revoked";
    internal const string AccountInactiveError = "account_inactive";
    internal const string NotAuthedError = "not_authed";
    internal const string MissingScopeError = "missing_scope";
    internal const string RateLimitedError = "ratelimited";
    internal const string EnterpriseIsRestrictedError = "enterprise_is_restricted";
    internal const string NotInChannelError = "not_in_channel";
    internal const string ChannelNotFoundError = "channel_not_found";
    internal const string ThreadNotFoundError = "thread_not_found";
    internal const string OtherErrorLabel = "other";
    internal const string HttpStatusErrorPrefix = "http_";

    internal const string ThreadBroadcastSubtype = "thread_broadcast";
    internal const string FileShareSubtype = "file_share";
    internal const string BotMessageSubtype = "bot_message";

    internal const string MentionQueryFormat = "<@{0}>";
    internal const string OwnMessagesQueryFormat = "from:<@{0}>";
    internal const string WindowedQueryFormat = "{0} after:{1}";
    internal const string SearchDateFormat = "yyyy-MM-dd";
}
