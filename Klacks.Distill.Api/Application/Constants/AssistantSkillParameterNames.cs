// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The names of the arguments of the read skills, as the model sends them, and the values of the three list-valued ones (state, kind
/// and sort of a note list).
/// </summary>
public static class AssistantSkillParameterNames
{
    public const string State = "state";
    public const string MinImportance = "min_importance";
    public const string Kind = "kind";
    public const string Playbook = "playbook";
    public const string AccountId = "account_id";
    public const string HasDeadline = "has_deadline";
    public const string ReceivedOn = "received_on";
    public const string ReceivedSince = "received_since";
    public const string ReceivedBefore = "received_before";
    public const string Sort = "sort";
    public const string Take = "take";
    public const string Words = "words";
    public const string Id = "id";
    public const string Topic = "topic";
    public const string NoteIds = "note_ids";
    public const string Done = "done";
    public const string KeptOpen = "kept_open";
    public const string Tokens = "tokens";
    public const string Language = "language";
    public const string Enabled = "enabled";
    public const string Voice = "voice";
    public const string Minutes = "minutes";

    public const string StateOpen = "open";
    public const string StateSteppedBack = "stepped_back";
    public const string StateDone = "done";
    public const string StateAll = "all";

    public const string KindRequest = "request";
    public const string KindReply = "reply";
    public const string KindNotification = "notification";

    public const string SortImportance = "importance";
    public const string SortReceived = "received";
}
