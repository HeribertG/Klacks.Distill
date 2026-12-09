// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The fixed catalogue of assistant skills, built once from the registered skills. It refuses a skill whose name is not
/// snake_case, a duplicate name and a skill that is not read-only unless it is an action skill (<see cref="IAssistantActionSkill"/>, which
/// writes nothing itself and only hands a request to the proposer), and describes every skill
/// as an LLMFunction (through <see cref="AssistantSkillSchemaBuilder"/>) so every request carries the whole catalogue.
/// <see cref="RestrictToReadAndNavigation"/> takes every action skill out for the rest of the request the catalogue lives in (it is
/// registered per request): such a skill is then neither offered nor found, so a call the model makes anyway cannot run.
/// @param skills - The registered skills in the order they are offered to the model
/// </summary>

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

public sealed partial class AssistantSkillCatalogue
{
    private readonly Dictionary<string, IAssistantSkill> _byName = new(StringComparer.OrdinalIgnoreCase);
    private bool _readAndNavigationOnly;

    public AssistantSkillCatalogue(IEnumerable<IAssistantSkill> skills)
    {
        var ordered = new List<IAssistantSkill>();
        foreach (var skill in skills)
        {
            if (!NameRule().IsMatch(skill.Name))
            {
                throw new InvalidOperationException($"The skill name '{skill.Name}' is not valid.");
            }

            if (!skill.IsReadOnly && skill is not IAssistantActionSkill)
            {
                throw new InvalidOperationException($"The skill '{skill.Name}' is not read-only.");
            }

            if (!_byName.TryAdd(skill.Name, skill))
            {
                throw new InvalidOperationException($"The skill name '{skill.Name}' is used twice.");
            }

            ordered.Add(skill);
        }

        Skills = ordered;
        Functions = ordered.Select(AssistantSkillSchemaBuilder.Describe).ToList();
    }

    public IReadOnlyList<IAssistantSkill> Skills { get; private set; }

    public IReadOnlyList<LLMFunction> Functions { get; private set; }

    public void RestrictToReadAndNavigation()
    {
        _readAndNavigationOnly = true;
        Skills = [.. Skills.Where(skill => skill is not IAssistantActionSkill)];
        Functions = [.. Skills.Select(AssistantSkillSchemaBuilder.Describe)];
    }

    public IAssistantSkill? Find(string? name) =>
        name is not null && _byName.TryGetValue(name, out var skill) && !(_readAndNavigationOnly && skill is IAssistantActionSkill)
            ? skill
            : null;

    [GeneratedRegex(AssistantSkillConstants.NamePattern)]
    private static partial Regex NameRule();
}
