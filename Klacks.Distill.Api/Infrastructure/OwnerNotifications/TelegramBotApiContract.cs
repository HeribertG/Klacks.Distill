// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The one place that spells the owner's notification bot service: its fixed base address (the service's host followed by a bot path
/// and the token), the three calls Distill makes (one to learn the bot's name, one to read the pairing code, one to deliver a
/// notification: the only send call in the whole Api, see the guard tests), the keys of the updates query and the fixed limits
/// (time limit, answer caps, page size). Every other file refers to these constants and never writes a call name or the address
/// itself; this file writes each of them once, as the constant.
/// </summary>
public static class TelegramBotApiContract
{
    public const string HttpClientName = "owner-notification-bot";
    public const string BaseUrl = "https://api.telegram.org/bot";
    public const string GetMe = "getMe";
    public const string GetUpdates = "getUpdates";
    public const string SendMessage = "sendMessage";

    public const string OffsetKey = "offset";
    public const string LimitKey = "limit";
    public const string TimeoutKey = "timeout";
    public const string AllowedUpdatesKey = "allowed_updates";
    public const string AllowedUpdatesValue = "[\"message\"]";

    public const char PathSeparator = '/';
    public const char QueryMark = '?';
    public const char QueryJoin = '&';
    public const char QueryAssign = '=';

    public const string PrivateChatType = "private";
    public const string StartCommandPrefix = "/start ";

    public const int SendTimeoutSeconds = 15;
    public const int UpdatesLimit = 20;
    public const int UpdatesTimeoutSeconds = 0;
    public const int MaxJsonDepth = 16;
    public const int MaxErrorBodyBytes = 4096;
    public const int LeadingBytes = 512;
    public const int UpdateIdDepth = 3;
    public const long MaxResponseBytes = 65536;
    public const long MaxUpdatesResponseBytes = 524288;

    public static readonly Uri BaseUri = new(BaseUrl);

    public static readonly IReadOnlySet<string> UpdatesQueryKeys =
        new HashSet<string>(StringComparer.Ordinal) { OffsetKey, LimitKey, TimeoutKey, AllowedUpdatesKey };
}
