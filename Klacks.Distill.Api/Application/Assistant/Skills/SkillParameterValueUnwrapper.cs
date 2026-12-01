// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Unwraps skill argument values that arrive as JsonElement (from tool-call JSON deserialized into a dictionary) into plain CLR
/// values, so validation and reading share one canonical unwrap. Ported from Klacks.Api.
/// @param value - Raw argument value: a JsonElement or an already plain CLR value
/// </summary>

using System.Text.Json;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

public static class SkillParameterValueUnwrapper
{
    public static object? Unwrap(object? value) =>
        value is JsonElement element ? UnwrapJsonElement(element) : value;

    private static object? UnwrapJsonElement(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.TryGetInt64(out var integer) ? integer : element.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => element.GetRawText(),
    };
}
