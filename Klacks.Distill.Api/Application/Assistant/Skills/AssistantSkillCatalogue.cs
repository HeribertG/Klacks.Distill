// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The fixed catalogue of assistant skills, built once from the registered skills. It refuses a skill whose name is not
/// snake_case, a duplicate name and a skill that is not read-only unless it is an action skill (<see cref="IAssistantActionSkill"/>, which
/// writes nothing itself and only hands a request to the proposer), and describes every skill
/// as an LLMFunction so every request carries the whole catalogue.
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
        Functions = ordered.Select(Describe).ToList();
    }

    public IReadOnlyList<IAssistantSkill> Skills { get; }

    public IReadOnlyList<LLMFunction> Functions { get; }

    public IAssistantSkill? Find(string? name) =>
        name is not null && _byName.TryGetValue(name, out var skill) ? skill : null;

    [GeneratedRegex(AssistantSkillConstants.NamePattern)]
    private static partial Regex NameRule();

    private static LLMFunction Describe(IAssistantSkill skill) => new()
    {
        Name = skill.Name,
        Description = skill.Description,
        Parameters = skill.Parameters.ToDictionary(parameter => parameter.Name, parameter => (object)Schema(parameter)),
        RequiredParameters = skill.Parameters.Where(parameter => parameter.Required).Select(parameter => parameter.Name).ToList(),
    };

    private static Dictionary<string, object> Schema(SkillParameter parameter)
    {
        var schema = new Dictionary<string, object>
        {
            [AssistantSkillConstants.SchemaTypeKey] = parameter.Type switch
            {
                SkillParameterType.Integer => AssistantSkillConstants.SchemaTypeInteger,
                SkillParameterType.Boolean => AssistantSkillConstants.SchemaTypeBoolean,
                SkillParameterType.IdList => AssistantSkillConstants.SchemaTypeArray,
                _ => AssistantSkillConstants.SchemaTypeString,
            },
            [AssistantSkillConstants.SchemaDescriptionKey] = parameter.Description,
        };

        if (parameter.Type == SkillParameterType.Date)
        {
            schema[AssistantSkillConstants.SchemaFormatKey] = AssistantSkillConstants.SchemaFormatDate;
        }

        if (parameter.Type == SkillParameterType.IdList)
        {
            schema[AssistantSkillConstants.SchemaItemsKey] = new Dictionary<string, object>
            {
                [AssistantSkillConstants.SchemaTypeKey] = AssistantSkillConstants.SchemaTypeString,
            };
            schema[AssistantSkillConstants.SchemaMinItemsKey] = 1;
            schema[AssistantSkillConstants.SchemaMaxItemsKey] = AssistantActionDefaults.MaxTargets;
        }

        if (parameter.Type == SkillParameterType.Enum && parameter.EnumValues is { Count: > 0 } values)
        {
            schema[AssistantSkillConstants.SchemaEnumKey] = values.ToList();
        }

        return schema;
    }
}
