// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// One declared parameter of an assistant skill.
/// </summary>
/// <param name="Name">Argument name as the model sends it</param>
/// <param name="Description">English description shown to the model</param>
/// <param name="Type">Expected type of the value</param>
/// <param name="Required">True when the skill cannot run without the argument</param>
/// <param name="EnumValues">The allowed values of an Enum parameter</param>
public record SkillParameter(
    string Name,
    string Description,
    SkillParameterType Type,
    bool Required,
    IReadOnlyList<string>? EnumValues = null);
