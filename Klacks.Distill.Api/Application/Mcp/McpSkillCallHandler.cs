// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// Runs one tool call of a connected tool through the same single-call check chain as the chat (<see cref="AssistantSkillInvoker"/>).
/// A name the token cannot call, a hidden skill and a skill that only proposes an action all answer UnknownTool and never repeat the
/// name. The whole call runs while it holds the lease of its token in <see cref="McpTokenCallGate"/> (a second call of the token waits,
/// then answers Busy without a body; the endpoint turns it into a protocol error), because the token's pseudonym map is used by the
/// masking session, the restore of the arguments and the masking of the result. The call is cut after
/// <see cref="McpCallLimits.CallTimeout"/> (TimedOut); the limit is cooperative: it cancels the token the skill and its database calls
/// receive, so a step that does not observe the token runs on until it returns, and only then does the call answer TimedOut. Accounts
/// in notify-only mode are taken out of an account list (<see cref="McpAccountVisibility"/>). A result is masked with the token's
/// session, held back when the output net still finds a value (PseudonymRefused), put into the untrusted frame
/// (<see cref="McpUntrustedFrame"/>) when the skill reports text written outside Distill, and cut to the result limit. When the numbers
/// of the map run out while masking, the map is renewed and the call answers PseudonymRefused with the fixed list-again text. A failure
/// carries a fixed code and parameter names only. No model is asked and nothing is logged here but the skill name and the type of an
/// exception.
/// </summary>
/// <param name="tools">The skills a token may call</param>
/// <param name="sessions">Makes the masking session of the token</param>
/// <param name="maps">Renews the map of a token whose numbers ran out</param>
/// <param name="gate">Lets one call of a token run at a time</param>
/// <param name="limits">How long a call waits and runs</param>
/// <param name="logger">Receives skill names and exception types from the check chain</param>
public sealed class McpSkillCallHandler(
    McpToolCatalog tools,
    McpSessionFactory sessions,
    McpPseudonymMapStore maps,
    McpTokenCallGate gate,
    McpCallLimits limits,
    ILogger<McpSkillCallHandler> logger)
{
    private const string EmptyResultJson = "null";

    private readonly AssistantSkillInvoker _invoker = new(logger);

    /// <param name="context">The token that calls</param>
    /// <param name="toolName">The name the caller sent</param>
    /// <param name="arguments">The arguments the caller sent</param>
    /// <param name="cancellationToken">Ends the call when the caller gives up</param>
    public async Task<McpToolCallResult> CallAsync(
        McpCallContext context, string? toolName, IDictionary<string, JsonElement>? arguments, CancellationToken cancellationToken)
    {
        var skill = tools.Find(context.AccessMode, toolName);
        if (skill is null)
        {
            return McpToolCallResult.Failure(
                McpErrorCodes.UnknownTool, McpCallOutcome.UnknownTool, McpDefaults.UnknownToolName, context.IsMasked,
                message: McpServerTexts.UnknownTool);
        }

        using var lease = await gate.EnterAsync(context.TokenId, cancellationToken);
        if (lease is null)
        {
            return McpToolCallResult.Refused(McpCallOutcome.Busy, skill.Name, context.IsMasked);
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(limits.CallTimeout);
        try
        {
            return await RunAsync(context, skill, arguments, limit.Token);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return McpToolCallResult.Failure(
                McpErrorCodes.TimedOut, McpCallOutcome.TimedOut, skill.Name, context.IsMasked, message: McpServerTexts.TimedOut);
        }
    }

    private async Task<McpToolCallResult> RunAsync(
        McpCallContext context, IAssistantSkill skill, IDictionary<string, JsonElement>? arguments, CancellationToken cancellationToken)
    {
        var session = await sessions.CreateAsync(context.TokenId, context.Masking, cancellationToken);
        var invocation = await _invoker.InvokeAsync(skill, ToArguments(arguments), session, cancellationToken);
        if (!invocation.Result.Success)
        {
            return Failed(context, skill, invocation);
        }

        JsonNode? node;
        try
        {
            node = AssistantResultMasker.Mask(
                McpAccountVisibility.Apply(invocation.Result.Data), invocation.Result.IsDistillAuthored, session);
        }
        catch (PseudonymOrdinalLimitException)
        {
            maps.Rotate(context.TokenId);
            return McpToolCallResult.Failure(
                AssistantSkillErrors.PseudonymRefused, McpCallOutcome.PseudonymRefused, skill.Name, context.IsMasked,
                message: McpServerTexts.ListAgain);
        }

        if (McpOutputNet.Withholds(session, node, invocation.Result.IsDistillAuthored))
        {
            return McpToolCallResult.Failure(
                AssistantSkillErrors.PseudonymRefused, McpCallOutcome.ResultWithheld, skill.Name, context.IsMasked,
                message: McpServerTexts.ResultWithheld);
        }

        var released = invocation.Result.ContainsExternalContent ? McpUntrustedFrame.Wrap(node) : node;
        var json = released?.ToJsonString(AssistantToolRunner.ResultJson) ?? EmptyResultJson;
        var text = McpResultTruncation.Cut(json, out var truncated);
        return new McpToolCallResult(text, false, truncated ? McpCallOutcome.Truncated : McpCallOutcome.Ok, skill.Name, context.IsMasked);
    }

    private static McpToolCallResult Failed(McpCallContext context, IAssistantSkill skill, AssistantSkillInvocation invocation)
    {
        var code = invocation.Result.ErrorCode ?? AssistantSkillErrors.SkillFailed;
        return McpToolCallResult.Failure(code, OutcomeOf(code), skill.Name, context.IsMasked, invocation.Details);
    }

    private static McpCallOutcome OutcomeOf(string code) => code switch
    {
        AssistantSkillErrors.InvalidParameter => McpCallOutcome.InvalidParameter,
        AssistantSkillErrors.PseudonymRefused => McpCallOutcome.PseudonymRefused,
        _ => McpCallOutcome.ToolFailed,
    };

    private static Dictionary<string, object?> ToArguments(IDictionary<string, JsonElement>? arguments) =>
        arguments is null
            ? []
            : arguments.ToDictionary(pair => pair.Key, pair => (object?)pair.Value, StringComparer.Ordinal);
}
