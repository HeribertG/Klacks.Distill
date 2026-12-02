// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// One event of the stream of an assistant turn, built only by the factory methods so the names and fields stay the fixed set of
/// <see cref="AssistantSseEvents"/>. The data of a content event is the answer text, so the string form shows the event name only.
/// </summary>
/// <param name="Name">The event name</param>
/// <param name="Data">The fields of the event, written as one JSON object</param>
public sealed record AssistantStreamEvent(string Name, IReadOnlyDictionary<string, object> Data)
{
    public static AssistantStreamEvent Start() => new(AssistantSseEvents.StreamStart, new Dictionary<string, object>());

    public static AssistantStreamEvent Content(string text) =>
        new(AssistantSseEvents.Content, new Dictionary<string, object> { [AssistantSseEvents.TextField] = text });

    public static AssistantStreamEvent FunctionCall(string skill) =>
        new(AssistantSseEvents.FunctionCall, new Dictionary<string, object> { [AssistantSseEvents.SkillField] = skill });

    public static AssistantStreamEvent FunctionResult(string skill, bool success) =>
        new(
            AssistantSseEvents.FunctionResult,
            new Dictionary<string, object> { [AssistantSseEvents.SkillField] = skill, [AssistantSseEvents.SuccessField] = success });

    public static AssistantStreamEvent Done(int skillsUsed) =>
        new(AssistantSseEvents.Done, new Dictionary<string, object> { [AssistantSseEvents.SkillsUsedField] = skillsUsed });

    public static AssistantStreamEvent Error(AssistantErrorCode code) =>
        new(AssistantSseEvents.Error, new Dictionary<string, object> { [AssistantSseEvents.CodeField] = code.ToString() });

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Name)).Append(" = ").Append(Name);
        return true;
    }
}
