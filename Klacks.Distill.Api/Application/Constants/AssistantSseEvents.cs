// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The names of the server-sent events of an assistant turn and of the fields their data carries. The events hold nothing but the
/// restored answer text, the name of a catalogue skill, a flag, a code or the number of successful skill calls of the turn: never a parameter, a
/// result or a pseudonym. The two action events carry the card Distill renders: ids, the kind, the outcome, values from the fixed domain
/// of the kind and the topics of the notes, read by id from the notes the assistant may see (never taken from the model). A navigate
/// event carries the fixed target add_account and the name of one source kind (a value of the enum, never a parameter text, a URL or
/// a result).
/// </summary>

namespace Klacks.Distill.Api.Application.Constants;

public static class AssistantSseEvents
{
    public const string StreamStart = "stream_start";
    public const string Content = "content";
    public const string FunctionCall = "function_call";
    public const string FunctionResult = "function_result";
    public const string Done = "done";
    public const string Error = "error";
    public const string ActionProposed = "action_proposed";
    public const string ActionResult = "action_result";
    public const string Navigate = "navigate";

    public const string TextField = "text";
    public const string SkillField = "skill";
    public const string SuccessField = "success";
    public const string CodeField = "code";
    public const string SkillsUsedField = "skillsUsed";
    public const string PendingIdField = "pendingId";
    public const string ReplacedIdField = "replacedId";
    public const string LogIdField = "logId";
    public const string KindField = "kind";
    public const string OutcomeField = "outcome";
    public const string CountField = "count";
    public const string ValueField = "value";
    public const string BeforeField = "before";
    public const string ExpiresUtcField = "expiresUtc";
    public const string NotesField = "notes";
    public const string CanUndoField = "canUndo";
    public const string TargetField = "target";

    public const string AddAccountTarget = "add_account";

    public const string ChannelSetupTarget = "channel_setup";
}
