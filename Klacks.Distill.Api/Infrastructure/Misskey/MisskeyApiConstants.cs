// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// Fixed values of the Misskey API as Distill uses it: the HTTP limits (also as <see cref="ClientOptions"/>), the fixed generic user
/// agent, the bearer scheme, the request field names, the JSON property names of the answers, the length limits of what a server
/// says about itself and the route labels of the log lines. The server host is never a constant: it is the owner's own and always
/// comes from the stored account.
/// </summary>
internal static class MisskeyApiConstants
{
    internal const string HttpClientName = "Misskey";
    internal const string UserAgent = "Klacks.Distill";
    internal const string BearerScheme = "Bearer";
    internal const int HttpTimeoutSeconds = 30;
    internal const long MaxResponseBytes = 2L * 1024 * 1024;
    internal const int MaxJsonDepth = 16;
    internal const int MaxRequestBodyBytes = 1024;
    internal const int MaxVersionChars = 64;
    internal const int MaxServerNameChars = 80;

    internal const string MetaRoute = "meta";
    internal const string CheckRoute = "check";
    internal const string ListRoute = "list";
    internal const string ChatRoute = "chat";
    internal const string NoteRoute = "note";
    internal const string MessageRoute = "message";
    internal const string InvalidHostLabel = "invalid-host";
    internal const string InvalidTokenLabel = "invalid-token";
    internal const string InvalidIdLabel = "invalid-id";
    internal const string InvalidSessionLabel = "invalid-session";
    internal const string InvalidLimitLabel = "invalid-limit";

    internal const string DetailField = "detail";
    internal const string LimitField = "limit";
    internal const string MarkAsReadField = "markAsRead";
    internal const string IncludeTypesField = "includeTypes";
    internal const string SinceIdField = "sinceId";
    internal const string UntilIdField = "untilId";
    internal const string RoomField = "room";
    internal const string NoteIdField = "noteId";
    internal const string MessageIdField = "messageId";

    internal const string IdProperty = "id";
    internal const string TypeProperty = "type";
    internal const string CreatedAtProperty = "createdAt";
    internal const string NoteProperty = "note";
    internal const string UserProperty = "user";
    internal const string UserIdProperty = "userId";
    internal const string UserNameProperty = "username";
    internal const string HostProperty = "host";
    internal const string DisplayNameProperty = "name";
    internal const string BotProperty = "isBot";
    internal const string TextProperty = "text";
    internal const string WarningProperty = "cw";
    internal const string VisibilityProperty = "visibility";
    internal const string ReplyIdProperty = "replyId";
    internal const string FileIdsProperty = "fileIds";
    internal const string FilesProperty = "files";
    internal const string FromUserIdProperty = "fromUserId";
    internal const string FromUserProperty = "fromUser";
    internal const string ToRoomIdProperty = "toRoomId";
    internal const string FileIdProperty = "fileId";
    internal const string FileProperty = "file";
    internal const string VersionProperty = "version";
    internal const string UriProperty = "uri";
    internal const string OkProperty = "ok";
    internal const string TokenProperty = "token";

    internal static readonly NetworkClientOptions ClientOptions =
        new(HttpTimeoutSeconds, MaxResponseBytes, MaxJsonDepth, UserAgent, null);
}
