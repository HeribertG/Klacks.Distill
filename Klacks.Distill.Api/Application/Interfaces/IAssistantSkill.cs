// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// One skill the assistant model may call. A skill that is not read-only must be an <see cref="IAssistantActionSkill"/>; the catalogue
/// refuses any other.
/// </summary>
public interface IAssistantSkill
{
    string Name { get; }

    string Description { get; }

    IReadOnlyList<SkillParameter> Parameters { get; }

    bool IsReadOnly { get; }

    Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken);
}
