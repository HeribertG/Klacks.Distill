// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// The one source of the JSON schema of an assistant skill: the function description the chat offers the model, and the input schema the
/// MCP bridge offers a connected tool. Both come from the same declared parameters, so a parameter is described once.
/// </summary>
public static class AssistantSkillSchemaBuilder
{
    /// <summary>The function description of a skill as the chat offers it to the model.</summary>
    /// <param name="skill">The skill to describe</param>
    public static LLMFunction Describe(IAssistantSkill skill) => new()
    {
        Name = skill.Name,
        Description = skill.Description,
        Parameters = skill.Parameters.ToDictionary(parameter => parameter.Name, parameter => (object)Schema(parameter)),
        RequiredParameters = skill.Parameters.Where(parameter => parameter.Required).Select(parameter => parameter.Name).ToList(),
    };

    /// <summary>The JSON-schema object of a skill's arguments: its parameters, the required ones, and no other argument allowed.</summary>
    /// <param name="skill">The skill whose arguments the schema describes</param>
    public static JsonElement InputSchema(IAssistantSkill skill)
    {
        var schema = new Dictionary<string, object>
        {
            [AssistantSkillConstants.SchemaTypeKey] = AssistantSkillConstants.SchemaTypeObject,
            [AssistantSkillConstants.SchemaPropertiesKey] = skill.Parameters.ToDictionary(parameter => parameter.Name, Schema),
            [AssistantSkillConstants.SchemaAdditionalPropertiesKey] = false,
        };
        var required = skill.Parameters.Where(parameter => parameter.Required).Select(parameter => parameter.Name).ToList();
        if (required.Count > 0)
        {
            schema[AssistantSkillConstants.SchemaRequiredKey] = required;
        }

        return JsonSerializer.SerializeToElement(schema);
    }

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
