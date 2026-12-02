// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Bounds of one Hacker News pass. <see cref="WatchDays"/> is how far back an own story, comment or poll is watched (threads close to
/// new comments after two weeks, plus one day), <see cref="MaxWatchedItems"/> caps the watched own items and
/// <see cref="MaxOwnItemFetches"/> the own-item requests of one pass; <see cref="MaxReplyFetchesPerPass"/> caps the reply requests and
/// <see cref="MaxNewMessagesPerPass"/> the messages of one pass; <see cref="MaxKidsPerItem"/> caps the reply ids read from one item.
/// <see cref="MaxBodyChars"/> cuts a plain text, <see cref="MaxHtmlChars"/> cuts the HTML before it is parsed,
/// <see cref="MaxTitleChars"/> and <see cref="MaxSenderNameChars"/> cap a title and a sender name, and
/// <see cref="MaxUserNameInputChars"/> is the longest user name text the owner may send.
/// </summary>
public static class HackerNewsDefaults
{
    public const int WatchDays = 15;
    public const int MaxWatchedItems = 30;
    public const int MaxOwnItemFetches = 31;
    public const int MaxReplyFetchesPerPass = 60;
    public const int MaxNewMessagesPerPass = 50;
    public const int MaxKidsPerItem = 2000;
    public const int MaxBodyChars = 3000;
    public const int MaxHtmlChars = 20000;
    public const int MaxTitleChars = 200;
    public const int MaxSenderNameChars = 80;
    public const int MaxUserNameInputChars = 64;
}
