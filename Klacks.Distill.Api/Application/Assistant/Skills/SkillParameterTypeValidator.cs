// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Validates the arguments of one skill call against the declared parameters, so a missing required argument or a value that does
/// not fit its declared type is refused at dispatch time instead of silently degrading to a default inside the skill. The texts
/// name the parameter and the expected type, never the received value. A JSON object or array is never a value of any declared type.
/// Undeclared arguments are ignored. Ported from Klacks.Api.
/// @param declared - The parameters the skill declares
/// @param parameters - Raw invocation arguments
/// </summary>

using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

public static class SkillParameterTypeValidator
{
    public static IReadOnlyList<string> Validate(
        IReadOnlyList<SkillParameter> declared,
        IReadOnlyDictionary<string, object?> parameters)
    {
        var errors = new List<string>();

        foreach (var parameter in declared)
        {
            parameters.TryGetValue(parameter.Name, out var raw);
            if (parameter.Type == SkillParameterType.IdList)
            {
                ValidateIdList(parameter, raw, errors);
                continue;
            }

            if (raw is JsonElement { ValueKind: JsonValueKind.Object or JsonValueKind.Array })
            {
                errors.Add(string.Format(AssistantSkillConstants.MustBeFormat, parameter.Name, Expected(parameter)));
                continue;
            }

            var value = SkillParameterValueUnwrapper.Unwrap(raw);

            if (value is null || (value is string text && string.IsNullOrWhiteSpace(text)))
            {
                if (parameter.Required)
                {
                    errors.Add(string.Format(AssistantSkillConstants.RequiredFormat, parameter.Name));
                }

                continue;
            }

            var expected = FindMismatch(parameter, value);
            if (expected is not null)
            {
                errors.Add(string.Format(AssistantSkillConstants.MustBeFormat, parameter.Name, expected));
            }
        }

        return errors;
    }

    private static void ValidateIdList(SkillParameter parameter, object? raw, List<string> errors)
    {
        if (raw is null or JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined })
        {
            if (parameter.Required)
            {
                errors.Add(string.Format(AssistantSkillConstants.RequiredFormat, parameter.Name));
            }

            return;
        }

        if (!AssistantIdListReader.TryRead(raw, out _))
        {
            errors.Add(string.Format(AssistantSkillConstants.MustBeFormat, parameter.Name, AssistantSkillConstants.ExpectedIdList));
        }
    }

    private static string Expected(SkillParameter parameter) => parameter.Type switch
    {
        SkillParameterType.IdList => AssistantSkillConstants.ExpectedIdList,
        SkillParameterType.Integer => AssistantSkillConstants.ExpectedInteger,
        SkillParameterType.Boolean => AssistantSkillConstants.ExpectedBoolean,
        SkillParameterType.Date => AssistantSkillConstants.ExpectedDate,
        SkillParameterType.Enum => DescribeEnum(parameter),
        _ => AssistantSkillConstants.ExpectedText,
    };

    private static string? FindMismatch(SkillParameter parameter, object value) => parameter.Type switch
    {
        SkillParameterType.Integer => SkillParameterConverter.TryConvert(typeof(int), value, out _) ? null : AssistantSkillConstants.ExpectedInteger,
        SkillParameterType.Boolean => SkillParameterConverter.TryConvert(typeof(bool), value, out _) ? null : AssistantSkillConstants.ExpectedBoolean,
        SkillParameterType.Date => SkillParameterConverter.TryConvert(typeof(DateOnly), value, out _) ? null : AssistantSkillConstants.ExpectedDate,
        SkillParameterType.Enum => IsListed(parameter, value) ? null : DescribeEnum(parameter),
        _ => null,
    };

    private static bool IsListed(SkillParameter parameter, object value) =>
        value is string text
        && parameter.EnumValues is { Count: > 0 } allowed
        && allowed.Any(entry => string.Equals(entry, text.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string DescribeEnum(SkillParameter parameter) =>
        parameter.EnumValues is { Count: > 0 } allowed
            ? string.Format(AssistantSkillConstants.ExpectedOneOfFormat, string.Join(AssistantSkillConstants.EnumSeparator, allowed))
            : AssistantSkillConstants.ExpectedEnumFallback;
}
