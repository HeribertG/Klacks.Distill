// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Bounds of one Slack pass (design sections 3.3 to 3.5 and 6.3): the first-run window, the caps per pass, the thread follow window,
/// page sizes, the name cache and the prompt limits of a chat message. <see cref="OwnPostFollowDays"/> is how long a top-level channel
/// post of the owner is followed for replies; <see cref="MaxNameChars"/> caps a user or channel name taken from Slack.
/// A search walk reads at most <see cref="MaxSearchPages"/> pages that hold matches past its cursor; pages before the cursor (seen in
/// an earlier pass) do not count, up to <see cref="MaxSearchPagesWalked"/> pages in all. <see cref="AccountReadTimeLimit"/> bounds the Slack reading of one account in one pass (new messages and the re-read together;
/// model calls are not counted); <see cref="MaxNameLookupsPerPass"/> bounds the <c>users.info</c> calls of one account in one pass.
/// <see cref="FirstRunBacklogMessages"/> is the budget of messages from the <see cref="InitialBackfillDays"/> before an account's
/// backlog boundary (the moment it was connected, less <see cref="BacklogBoundaryClockMarginSeconds"/> for a clock difference to the
/// source) that may ever be captured for it; it is at most <see cref="MaxNewMessagesPerPass"/>. With the bot switch off, a message
/// that carries a bot id and a user id whose <c>is_bot</c> is not known is held back until a lookup decides; after
/// <see cref="MaxBotCheckFailures"/> passes in which that user's own lookup failed, the carried bot id decides.
/// The read-state check (feature F37) asks <c>conversations.info</c> for at most <see cref="MaxReadStateInfoCallsPerPass"/> direct or
/// group conversations per pass (those of the newest notes first); a recheck on the owner's return asks about at most
/// <see cref="MaxRecheckCandidates"/> notes, each with one call for the read state and one page of at most
/// <see cref="RecheckAnswerPageLimit"/> messages for the answered flag.
/// </summary>
public static class SlackDefaults
{
    public const int InitialBackfillDays = 7;
    public const int SearchOverlapDays = 1;
    public const int MaxNewMessagesPerPass = 50;
    public const int FirstRunBacklogMessages = 50;
    public const int BacklogBoundaryClockMarginSeconds = 120;
    public const int BacklogOpenDays = 7;
    public const int MaxConversationCallsPerPass = 60;
    public const int ReservedOldestPolledCalls = 15;
    public const int MaxThreadCallsPerPass = 40;
    public const int MaxDiscoveryCallsPerPass = 20;
    public const int MaxMentionRepliesCallsPerPass = 40;
    public const int MaxRereadsPerPass = 20;
    public const int MaxRereadPages = 2;
    public const int ThreadFollowDays = 7;
    public const int OwnPostFollowDays = 1;
    public const int MaxNameChars = 80;
    public const int ConversationListLimit = 999;
    public const int MaxConversationListPages = 10;
    public const int HistoryPageLimit = 200;
    public const int MaxHistoryPagesPerConversation = 5;
    public const int RepliesContextLimit = 50;
    public const int DiscoveryRepliesLimit = 1;
    public const int ProbeLimit = 1;
    public const int SearchPageCount = 100;
    public const int MaxSearchPages = 3;
    public const int MaxSearchPagesWalked = 10;
    public const int NameCacheHours = 24;
    public const int MaxCachedNames = 5000;
    public const int MaxChatBodyChars = 3000;
    public const int MaxContextLines = 3;
    public const int MaxContextLineChars = 400;
    public const int MaxContextChars = 1500;
    public const int AccountReadTimeLimitSeconds = 120;
    public const int MaxNameLookupsPerPass = 30;
    public const int MaxBotCheckFailures = 3;
    public const int MaxReadStateInfoCallsPerPass = 10;
    public const int MaxRecheckCandidates = 5;
    public const int RecheckAnswerPageLimit = 50;

    public static readonly TimeSpan AccountReadTimeLimit = TimeSpan.FromSeconds(AccountReadTimeLimitSeconds);
}
