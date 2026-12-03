// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed words an action skill hands to the model: the status of the call and the name of the action. Distill writes them; the
/// model is told that an action is done only when a status says so.
/// </summary>
public static class AssistantActionResults
{
    public const string AwaitingOwnerConfirmation = "awaiting_owner_confirmation";
    public const string Started = "started";
    public const string AlreadyRunning = "already_running";
    public const string Executed = "executed";
    public const string NothingToChange = "nothing_to_change";
    public const string TargetGone = "target_gone";
    public const string Refused = "refused";
    public const string Failed = "failed";

    public const string FetchNow = "fetch_now";
    public const string NotesDone = "notes_done";
    public const string NotesKeptOpen = "notes_kept_open";
    public const string DailyTokenLimit = "daily_token_limit";
    public const string NoteLanguage = "note_language";
    public const string SpokenReplies = "spoken_replies";
    public const string ReplyVoice = "reply_voice";
    public const string AutomaticReading = "automatic_reading";
    public const string ReadingInterval = "reading_interval";
}
