// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The names of the assistant skills, as the model calls them: the fourteen read skills, the two navigation skills and the nine action skills.
/// </summary>
public static class AssistantSkillNames
{
    public const string ListNotes = "list_notes";
    public const string CountNotes = "count_notes";
    public const string SearchNotes = "search_notes";
    public const string GetNote = "get_note";
    public const string GetPipelineStatus = "get_pipeline_status";
    public const string ListAccounts = "list_accounts";
    public const string ListFailedMessages = "list_failed_messages";
    public const string ListBulkMessages = "list_bulk_messages";
    public const string GetTokenBudget = "get_token_budget";
    public const string ExplainDistill = "explain_distill";
    public const string GetAssistantState = "get_assistant_state";
    public const string ListOwnerNotifications = "list_owner_notifications";
    public const string GetChannelSetup = "get_channel_setup";
    public const string GetSetupPlaybook = "get_setup_playbook";
    public const string OpenAddAccount = "open_add_account";
    public const string OpenChannelSetup = "open_channel_setup";
    public const string StartFetchNow = "start_fetch_now";
    public const string SetNotesDone = "set_notes_done";
    public const string SetNotesKeptOpen = "set_notes_kept_open";
    public const string SetDailyTokenLimit = "set_daily_token_limit";
    public const string SetNoteLanguage = "set_note_language";
    public const string SetSpokenReplies = "set_spoken_replies";
    public const string SetReplyVoice = "set_reply_voice";
    public const string SetAutomaticReading = "set_automatic_reading";
    public const string SetReadingInterval = "set_reading_interval";
}
