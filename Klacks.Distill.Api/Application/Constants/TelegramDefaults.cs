// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Bounds and fixed values of the Telegram source (design 3.3, 3.6 and 4.2, decisions D17 to D27 of plan 1g1). One pass reads at most
/// <see cref="MaxDialogPages"/> pages of <see cref="DialogPageSize"/> dialogs plus one call for the pinned dialogs, and at most
/// <see cref="MaxPeerCallsPerPass"/> history, probe and search calls, <see cref="ReservedOldestPolledCalls"/> of them for the chats
/// polled longest ago (the turn by priority stops at <see cref="MaxPriorityCallsPerPass"/>, checked before every call, also inside a
/// chat; a group is entered only while all its search calls are left, so the reserve holds at least one whole group search), at most <see cref="MaxHistoryPagesPerChatPerPass"/> history calls for one private chat (its first read included), and at
/// most <see cref="MaxSearchCallsPerGroupPerPass"/> mention searches for one group (when that cap ends a
/// group's search before it reached the group's cursor, the older mentions are given up and their number, as Telegram counts it, is
/// logged: a group is caught up at its share of a pass, at most <see cref="MaxNewMessagesPerPass"/> and fewer when other chats take
/// turns; mentions beyond the newest that many pages above its cursor are given up, and while more keep arriving than are delivered
/// this repeats), so at most <see cref="MaxPacedCallsPerPass"/> paced calls in all (with the spacing below, the bound of the time a
/// pass holds the account's session lock, apart from the time Telegram takes to answer); it reads at most
/// <see cref="MaxNewMessagesPerPass"/> new messages per chat and captures at most that many in all. Two calls of one account are at least
/// <see cref="MinCallSpacingMilliseconds"/> apart; a flood wait up to <see cref="FloodRetryThresholdSeconds"/> is retried by the library,
/// a longer one stops the account; a flood answer that names no seconds counts as <see cref="DefaultFloodWaitSeconds"/> (for the
/// account's and the sign-in's flood gate and the pass's stop). A connection test connects and reads the own user within
/// <see cref="ConnectionTestTimeoutSeconds"/>. The scan stops at the watermark less <see cref="WatermarkMarginMinutes"/>. User
/// <see cref="ServiceAccountUserId"/> is Telegram's own service account (login codes, new-login alerts) and is never noted.
/// An account switched to AI by its owner hands out the capped body of at most <see cref="MaxBodyChars"/> characters and, for a direct
/// message, the <see cref="ContextMessages"/> messages before it in the same chat; for a group mention or reply the replied-to message,
/// at most <see cref="MaxReplyContextCallsPerGroupPerPass"/> such reads per group and pass. Every context read is one of the chat calls
/// above, so the bounds still hold. Reading one stored message again (<see cref="MaxRereadsPerPass"/> of them at most per account pass,
/// each on its own connection) takes at most <see cref="MaxPacedCallsPerReread"/> paced calls: the pinned chats, the chat list pages
/// until the chat is found, and <see cref="RereadHistoryCalls"/> history calls.
/// Sign-in: at most <see cref="MaxPendingSignIns"/> waiting, each alive <see cref="SignInLifetimeSeconds"/>, <see cref="MaxCodeTries"/>
/// codes and <see cref="MaxPasswordTries"/> passwords, a new code not before <see cref="CodeResendAfterSeconds"/>. The device name shown
/// in the user's Telegram "Devices" list is <see cref="DeviceModel"/>.
/// The read state of chat notes (feature F37) takes no call of its own in a pass, except at most <see cref="MaxAnsweredChecksPerPass"/>
/// history calls that look for the owner's reply in a group (each one of the chat calls above); a recheck of notes on the owner's
/// return looks at most <see cref="MaxRecheckPeers"/> chats up, in the pinned chats and at most <see cref="MaxRecheckDialogPages"/>
/// chat list pages, with one history call each.
/// </summary>
public static class TelegramDefaults
{
    public const int MaxNewMessagesPerPass = SlackDefaults.MaxNewMessagesPerPass;
    public const int DialogPageSize = 100;
    public const int MaxDialogPages = 5;
    public const int MaxPeerCallsPerPass = 40;
    public const int MaxAnsweredChecksPerPass = 3;
    public const int MaxRecheckPeers = 5;
    public const int MaxRecheckDialogPages = 2;
    public const int ReservedOldestPolledCalls = 10;
    public const int MaxSearchCallsPerGroupPerPass = 10;
    public const int MaxHistoryPagesPerChatPerPass = 5;
    public const int MaxPriorityCallsPerPass = MaxPeerCallsPerPass - ReservedOldestPolledCalls;
    public const int PinnedDialogCalls = 1;
    public const int MaxPacedCallsPerPass = MaxDialogPages + PinnedDialogCalls + MaxPeerCallsPerPass;
    public const int HistoryPageSize = 50;
    public const int MaxBodyChars = 4000;
    public const int ContextMessages = 5;
    public const int MaxContextChars = SlackDefaults.MaxContextChars / SlackDefaults.MaxContextLines * ContextMessages;
    public const int MaxReplyContextCallsPerGroupPerPass = 5;
    public const int RereadHistoryCalls = 2;
    public const int MaxPacedCallsPerReread = PinnedDialogCalls + MaxDialogPages + RereadHistoryCalls;
    public const int MaxRereadsPerPass = MaxPacedCallsPerPass / MaxPacedCallsPerReread;
    public const int ProbeLimit = 1;
    public const int MinCallSpacingMilliseconds = 1000;
    public const int FloodRetryThresholdSeconds = 5;
    public const int DefaultFloodWaitSeconds = 5;
    public const int ConnectionTestTimeoutSeconds = 30;
    public const int MaxAutoReconnects = 1;
    public const int WatermarkMarginMinutes = 60;
    public const long ServiceAccountUserId = 777000;
    public const int MainFolderId = 0;
    public const int ArchiveFolderId = 1;
    public const int MaxNameChars = SlackDefaults.MaxNameChars;
    public const int MaxPendingSignIns = 2;
    public const int SignInLifetimeSeconds = 600;
    public const int MaxCodeTries = 3;
    public const int MaxPasswordTries = 3;
    public const int CodeResendAfterSeconds = 60;
    public const int LogOutTimeoutSeconds = 5;
    public const int PhoneLastDigits = 2;
    public const string DeviceModel = "Klacks Distill (read-only)";
    public const string DefaultDisplayName = "Telegram";
}
