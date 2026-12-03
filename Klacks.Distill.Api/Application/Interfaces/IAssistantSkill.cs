// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// One skill the assistant model may call. A skill that is not read-only must be an <see cref="IAssistantActionSkill"/>; the catalogue
/// refuses any other. Every skill also states, without a default, whether it is visible over MCP (<see cref="McpExposure"/>): a read-only
/// skill is <c>Read</c> or <c>Hidden</c>, an action skill <c>Propose</c> or <c>Hidden</c>.
/// </summary>
public interface IAssistantSkill
{
    string Name { get; }

    string Description { get; }

    IReadOnlyList<SkillParameter> Parameters { get; }

    bool IsReadOnly { get; }

    McpExposure McpExposure { get; }

    Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken);
}
