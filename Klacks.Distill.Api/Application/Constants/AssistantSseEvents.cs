// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The names of the server-sent events of an assistant turn and of the fields their data carries. The events hold nothing but the
/// restored answer text, the name of a catalogue skill, a flag, a code or the number of successful skill calls of the turn: never a parameter, a
/// result or a pseudonym.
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

    public const string TextField = "text";
    public const string SkillField = "skill";
    public const string SuccessField = "success";
    public const string CodeField = "code";
    public const string SkillsUsedField = "skillsUsed";
}
