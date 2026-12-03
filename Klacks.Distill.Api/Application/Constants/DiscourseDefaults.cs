// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Bounds and fixed values of the Discourse source. One pass reads at most <see cref="MaxListPages"/> notification pages of
/// <see cref="PageSize"/>, fetches at most <see cref="MaxPostFetchesPerPass"/> posts and takes at most
/// <see cref="MaxNewMessagesPerPass"/> messages, so a pass stays below the forum's limit of 50 requests per minute and key.
/// <see cref="MaxRawChars"/> cuts the post text before it is cleaned, <see cref="MaxBodyChars"/> after; <see cref="MaxTitleChars"/>
/// and <see cref="MaxSenderNameChars"/> cap a topic title and a sender name; <see cref="MaxForumInputChars"/> is the longest forum
/// text the owner may send. An authorisation: at most <see cref="MaxPendingAuthorisations"/> pending at once, each at most
/// <see cref="MaxAuthorisationSeconds"/> long (then kept <see cref="ExpiredGracePollIntervals"/> poll intervals more, so a poll can still
/// report the end), the forum asked at most every <see cref="MinPollIntervalSeconds"/>; an RSA key pair of
/// <see cref="RsaKeyBits"/> bits and a nonce of <see cref="NonceBytes"/> random bytes per attempt; the key is requested for
/// <see cref="ApplicationName"/> with the one scope <see cref="RequestedScope"/> and the padding <see cref="Padding"/>, and the forum
/// must speak at least version <see cref="MinAuthApiVersion"/> of the user API key protocol.
/// </summary>
public static class DiscourseDefaults
{
    public const int MaxListPages = 3;
    public const int PageSize = 60;
    public const int MaxPostFetchesPerPass = 20;
    public const int MaxNewMessagesPerPass = 20;
    public const int MaxBodyChars = 3000;
    public const int MaxRawChars = 20000;
    public const int MaxTitleChars = 200;
    public const int MaxSenderNameChars = 80;
    public const int MaxForumInputChars = 300;
    public const int MaxPendingAuthorisations = 3;
    public const int MaxAuthorisationSeconds = 600;
    public const int MinPollIntervalSeconds = 5;
    public const int ExpiredGracePollIntervals = 3;
    public const int RsaKeyBits = 3072;
    public const int NonceBytes = 16;
    public const string ApplicationName = "Klacks Distill (read-only)";
    public const string RequestedScope = "read";
    public const string Padding = "oaep";
    public const int MinAuthApiVersion = 4;
}
