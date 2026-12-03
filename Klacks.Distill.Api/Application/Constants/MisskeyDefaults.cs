// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Bounds and fixed values of the Misskey source. One pass reads at most <see cref="MaxListPages"/> notification pages of
/// <see cref="PageSize"/>, one chat history of <see cref="ChatPartnerLimit"/> partners and takes at most
/// <see cref="MaxNewMessagesPerPass"/> messages, so it stays below the server's limit for the notification list.
/// <see cref="ProbeLimit"/> is the page size of a probe request. <see cref="MaxRawChars"/> cuts a note text before it is cleaned,
/// <see cref="MaxBodyChars"/> after; <see cref="MaxSenderNameChars"/> caps a sender name; <see cref="MaxServerInputChars"/> is the
/// longest server text the owner may send. An authorisation: at most <see cref="MaxPendingAuthorisations"/> pending at once, each at
/// most <see cref="MaxAuthorisationSeconds"/> long (then kept <see cref="ExpiredGraceSeconds"/> more, <see cref="ExpiredGracePollIntervals"/>
/// poll intervals, so a poll can still report the end), the server asked every <see cref="PollIntervalSeconds"/> seconds; the token is
/// requested for <see cref="ApplicationName"/> with exactly <see cref="RequestedPermissions"/>. <see cref="ChatCursorKey"/> is the
/// conversation id of the chat cursor row; the notification row has an empty one. <see cref="MinBearerVersion"/> is the oldest server
/// version that accepts a bearer token.
/// </summary>
public static class MisskeyDefaults
{
    public const int PageSize = 50;
    public const int ProbeLimit = 1;
    public const int ChatPartnerLimit = 20;
    public const int MaxListPages = 3;
    public const int MaxNewMessagesPerPass = 20;
    public const int MaxBodyChars = 3000;
    public const int MaxRawChars = 20000;
    public const int MaxSenderNameChars = 80;
    public const int MaxServerInputChars = 300;
    public const int MaxPendingAuthorisations = 3;
    public const int MaxAuthorisationSeconds = 600;
    public const int PollIntervalSeconds = 5;
    public const int ExpiredGracePollIntervals = 3;
    public const int ExpiredGraceSeconds = PollIntervalSeconds * ExpiredGracePollIntervals;
    public const string ApplicationName = "Klacks Distill (read-only)";
    public const string RequestedPermissions = "read:notifications,read:chat";
    public const string ChatCursorKey = "chat";
    public const string MinBearerVersion = MisskeyVersionRule.MinimumBearerVersion;
}
