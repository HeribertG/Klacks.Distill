// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Reads one skill argument and converts it to the type the skill declared. Tool-call arguments arrive as JsonElement, which is
/// unwrapped to a plain CLR value first. A missing, null or unconvertible argument gives the default. Ported from Klacks.Api,
/// reduced to the types Distill skills use (text, integer, boolean, id, ISO date).
/// @param parameters - Raw invocation arguments
/// @param name - Argument name as declared by the skill
/// @param defaultValue - Returned when the argument is absent, null or not convertible
/// </summary>

namespace Klacks.Distill.Api.Application.Assistant.Skills;

public static class SkillParameterReader
{
    public static T? Read<T>(IReadOnlyDictionary<string, object?> parameters, string name, T? defaultValue = default)
    {
        if (!parameters.TryGetValue(name, out var raw) || SkillParameterValueUnwrapper.Unwrap(raw) is not { } value)
        {
            return defaultValue;
        }

        return SkillParameterConverter.TryConvert(typeof(T), value, out var converted) && converted is T typed
            ? typed
            : defaultValue;
    }
}
