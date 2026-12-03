// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// The single-call check chain the chat runner and the MCP bridge share. The arguments are restored through the session (a structure
/// the restore cannot handle is an InvalidParameter failure, and a canonical token the session never minted refuses the call), they are
/// checked against the declared parameters, and the skill runs. A skill that fails gives a fixed code, never its message; a cancellation
/// is not a failure and propagates. The log names the skill and the type of an exception, never an argument or a message.
/// </summary>
/// <param name="logger">Receives the skill name and the type of an exception</param>
internal sealed class AssistantSkillInvoker(ILogger logger)
{
    internal async Task<AssistantSkillInvocation> InvokeAsync(
        IAssistantSkill skill, IReadOnlyDictionary<string, object?> arguments, IPseudonymSession session, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, object?> restored;
        bool refused;
        try
        {
            restored = session.RestoreValues(arguments, out refused);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The arguments of assistant skill {Skill} could not be restored: {ExceptionType}", skill.Name, exception.GetType().Name);
            return new AssistantSkillInvocation(SkillResult.Failure(AssistantSkillErrors.InvalidParameter), [], PseudonymRefused: false);
        }

        if (refused)
        {
            return new AssistantSkillInvocation(SkillResult.Failure(AssistantSkillErrors.PseudonymRefused), [], PseudonymRefused: true);
        }

        var errors = SkillParameterTypeValidator.Validate(skill.Parameters, restored);
        if (errors.Count > 0)
        {
            return new AssistantSkillInvocation(SkillResult.Failure(AssistantSkillErrors.InvalidParameter), errors, PseudonymRefused: false);
        }

        try
        {
            return new AssistantSkillInvocation(await skill.ExecuteAsync(restored, cancellationToken), [], PseudonymRefused: false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Assistant skill {Skill} failed: {ExceptionType}", skill.Name, exception.GetType().Name);
            return new AssistantSkillInvocation(SkillResult.Failure(AssistantSkillErrors.SkillFailed), [], PseudonymRefused: false);
        }
    }
}
