// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Assistant.Navigation;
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

    public static AssistantStreamEvent ActionProposed(AssistantActionProposal proposal)
    {
        var pending = proposal.Pending;
        var data = Card(pending.Kind, pending.TargetIds.Count, pending.Value, pending.BeforeValue, proposal.Notes);
        data[AssistantSseEvents.PendingIdField] = pending.Id;
        data[AssistantSseEvents.ExpiresUtcField] = pending.ExpiresUtc;
        if (proposal.ReplacedId is { } replaced)
        {
            data[AssistantSseEvents.ReplacedIdField] = replaced;
        }

        return new(AssistantSseEvents.ActionProposed, data);
    }

    public static AssistantStreamEvent ActionResult(AssistantActionExecution execution)
    {
        var result = execution.Result;
        var data = Card(result.Kind, result.ChangedIds.Count, result.AfterValue, result.BeforeValue, execution.Notes);
        data[AssistantSseEvents.OutcomeField] = result.Outcome.ToString();
        data[AssistantSseEvents.CanUndoField] = result.LogId is not null && result.Outcome == AssistantActionOutcome.Executed
            && AssistantActionClassTable.CanBeUndone(result.Kind);
        if (result.LogId is { } logId)
        {
            data[AssistantSseEvents.LogIdField] = logId;
        }

        if (execution.PendingId is { } pendingId)
        {
            data[AssistantSseEvents.PendingIdField] = pendingId;
        }

        return new(AssistantSseEvents.ActionResult, data);
    }

    public static AssistantStreamEvent ActionCancelled(Guid pendingId) =>
        new(
            AssistantSseEvents.ActionResult,
            new Dictionary<string, object>
            {
                [AssistantSseEvents.PendingIdField] = pendingId,
                [AssistantSseEvents.OutcomeField] = AssistantActionOutcome.Cancelled.ToString(),
            });

    public static AssistantStreamEvent Navigate(AssistantNavigationRequest request) =>
        new(
            AssistantSseEvents.Navigate,
            request switch
            {
                { Target: AssistantNavigationTarget.AddAccount, Kind: { } kind } => new Dictionary<string, object>
                {
                    [AssistantSseEvents.TargetField] = AssistantSseEvents.AddAccountTarget,
                    [AssistantSseEvents.KindField] = kind.ToString(),
                },
                { Target: AssistantNavigationTarget.ChannelSetup, Kind: null } =>
                    new Dictionary<string, object> { [AssistantSseEvents.TargetField] = AssistantSseEvents.ChannelSetupTarget },
                _ => throw new ArgumentOutOfRangeException(nameof(request)),
            });

    public static AssistantStreamEvent Error(AssistantErrorCode code) =>
        new(AssistantSseEvents.Error, new Dictionary<string, object> { [AssistantSseEvents.CodeField] = code.ToString() });

    private static Dictionary<string, object> Card(
        AssistantActionKind kind, int count, string? value, string? before, IReadOnlyList<AssistantActionNote> notes)
    {
        var data = new Dictionary<string, object>
        {
            [AssistantSseEvents.KindField] = kind.ToString(),
            [AssistantSseEvents.CountField] = count,
            [AssistantSseEvents.NotesField] = notes,
        };
        if (value is not null)
        {
            data[AssistantSseEvents.ValueField] = value;
        }

        if (before is not null)
        {
            data[AssistantSseEvents.BeforeField] = before;
        }

        return data;
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Name)).Append(" = ").Append(Name);
        return true;
    }
}
