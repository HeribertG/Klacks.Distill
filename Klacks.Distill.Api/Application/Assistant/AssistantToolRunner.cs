// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Runs the skill calls of one round in the order the model made them and turns every outcome into a result entry for the next
/// round, together with the calls within the per-round limit (for the round's call list) and how many of them succeeded. Every entry carries the Distill-rendered summary of its arguments
/// (<see cref="AssistantCallSummary"/>), so a frame names the call it answers. Only the first <see cref="AssistantDefaults.MaxCallsPerRound"/> calls of a round run; every further one gets a fixed
/// TooManyCalls result and is neither announced nor looked at. Per call: a name outside the catalogue is refused (no event, and the
/// name the model chose is not repeated anywhere); the arguments are restored through the session (a structure nested too deeply for
/// that is an InvalidParameter result), and a canonical token this turn never minted refuses the call; the arguments are
/// checked against the declared parameters; the skill runs, and a skill that fails gives a fixed code, never its message. A success
/// and a failure alike are walked and masked before they are framed, and a failure carries codes and parameter names only. Events and
/// logs name the skill by its catalogue name, with success and duration; arguments and results are never logged or sent to the client.
/// @param catalogue - The skills the turn offered
/// @param logger - Receives skill name, success and duration, and the type of an exception
/// @param stopped - True once an action was proposed: the calls of the round after it neither run nor appear anywhere
/// </summary>

using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Assistant;

internal sealed class AssistantToolRunner(AssistantSkillCatalogue catalogue, ILogger logger, Func<bool>? stopped = null)
{
    private static readonly JsonSerializerOptions ResultJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal async Task<AssistantRoundResult> RunAsync(
        List<LLMFunctionCall> calls, IPseudonymSession session, Func<AssistantStreamEvent, Task> emit, CancellationToken cancellationToken)
    {
        var executable = ToolsetMembershipGuard.Apply(calls, [.. catalogue.Skills.Select(skill => skill.Name)], logger);
        var entries = new List<ToolResultEntry>(calls.Count);
        var listed = new List<ToolResultEntry>(Math.Min(calls.Count, AssistantDefaults.MaxCallsPerRound));
        var succeeded = 0;
        for (var position = 0; position < calls.Count; position++)
        {
            var call = calls[position];
            if (stopped?.Invoke() == true)
            {
                break;
            }

            if (position >= AssistantDefaults.MaxCallsPerRound)
            {
                entries.Add(TooManyCalls(call, session));
                continue;
            }

            var entry = executable.Contains(call)
                ? await RunOneAsync(call, session, emit, cancellationToken)
                : (Entry: new ToolResultEntry(AssistantSystemPrompt.UnknownSkillName, ToolsetMembershipConstants.RejectedResult), Success: false);
            entries.Add(entry.Entry);
            listed.Add(entry.Entry);
            if (entry.Success)
            {
                succeeded++;
            }
        }

        return new AssistantRoundResult(entries, listed, succeeded);
    }

    private ToolResultEntry TooManyCalls(LLMFunctionCall call, IPseudonymSession session)
    {
        var skill = catalogue.Find(call.FunctionName);
        return new ToolResultEntry(
            skill?.Name ?? AssistantSystemPrompt.UnknownSkillName,
            Render(SkillResult.Failure(AssistantSkillErrors.TooManyCalls), [], session),
            ArgumentSummary: skill is null ? string.Empty : AssistantCallSummary.Arguments(skill.Parameters, call.Parameters));
    }

    private async Task<(ToolResultEntry Entry, bool Success)> RunOneAsync(
        LLMFunctionCall call, IPseudonymSession session, Func<AssistantStreamEvent, Task> emit, CancellationToken cancellationToken)
    {
        var skill = catalogue.Find(call.FunctionName)!;
        await emit(AssistantStreamEvent.FunctionCall(skill.Name));
        var started = Stopwatch.GetTimestamp();
        var (result, details) = await ExecuteAsync(skill, call, session, cancellationToken);
        logger.LogInformation(
            "Assistant skill {Skill} finished: success {Success}, {DurationMs} ms",
            skill.Name, result.Success, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        await emit(AssistantStreamEvent.FunctionResult(skill.Name, result.Success));
        var entry = new ToolResultEntry(
            skill.Name, Render(result, details, session), result.Success && result.ContainsExternalContent,
            AssistantCallSummary.Arguments(skill.Parameters, call.Parameters));
        return (entry, result.Success);
    }

    private async Task<(SkillResult Result, IReadOnlyList<string> Details)> ExecuteAsync(
        IAssistantSkill skill, LLMFunctionCall call, IPseudonymSession session, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, object?> arguments = call.Parameters.ToDictionary(pair => pair.Key, pair => (object?)pair.Value);
        IReadOnlyDictionary<string, object?> restored;
        bool refused;
        try
        {
            restored = session.RestoreValues(arguments, out refused);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The arguments of assistant skill {Skill} could not be restored: {ExceptionType}", skill.Name, exception.GetType().Name);
            return (SkillResult.Failure(AssistantSkillErrors.InvalidParameter), []);
        }

        if (refused)
        {
            call.IsRejectedUnknownPseudonym = true;
            return (SkillResult.Failure(AssistantSkillErrors.PseudonymRefused), []);
        }

        var errors = SkillParameterTypeValidator.Validate(skill.Parameters, restored);
        if (errors.Count > 0)
        {
            return (SkillResult.Failure(AssistantSkillErrors.InvalidParameter), errors);
        }

        try
        {
            return (await skill.ExecuteAsync(restored, cancellationToken), []);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Assistant skill {Skill} failed: {ExceptionType}", skill.Name, exception.GetType().Name);
            return (SkillResult.Failure(AssistantSkillErrors.SkillFailed), []);
        }
    }

    private static string? Render(SkillResult result, IReadOnlyList<string> details, IPseudonymSession session)
    {
        JsonNode? node = result.Success
            ? AssistantResultMasker.Mask(result.Data, result.IsDistillAuthored, session)
            : AssistantResultMasker.Mask(new { Error = result.ErrorCode, Details = details }, distillAuthored: false, session);
        return node?.ToJsonString(ResultJson);
    }
}
