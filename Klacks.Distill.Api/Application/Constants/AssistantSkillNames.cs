// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The names of the ten read skills, as the model calls them.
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
}
