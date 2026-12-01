// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Converts one unwrapped argument value to a skill parameter type: the single place that decides what counts as an integer, a
/// boolean, a date or an id, shared by the reader and the validator so they cannot drift apart. Dates are ISO only (yyyy-MM-dd).
/// @param target - The CLR type the skill wants
/// @param value - The unwrapped argument value
/// @param converted - The converted value when the conversion succeeded
/// </summary>

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

internal static class SkillParameterConverter
{
    internal static bool TryConvert(Type target, object value, out object? converted)
    {
        converted = null;

        if (target.IsInstanceOfType(value))
        {
            converted = value;
            return true;
        }

        if (target == typeof(string))
        {
            converted = Convert.ToString(value, CultureInfo.InvariantCulture);
            return converted is not null;
        }

        if (target == typeof(int))
        {
            return TryInteger(value, out converted);
        }

        if (target == typeof(bool))
        {
            return TryBoolean(value, out converted);
        }

        if (target == typeof(Guid))
        {
            var parsed = Guid.TryParse(value as string, out var guid);
            converted = guid;
            return parsed;
        }

        if (target == typeof(DateOnly))
        {
            var parsed = DateOnly.TryParseExact(
                value as string, AssistantSkillConstants.IsoDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
            converted = date;
            return parsed;
        }

        return false;
    }

    private static bool TryInteger(object value, out object? converted)
    {
        converted = null;
        switch (value)
        {
            case long integer when integer >= int.MinValue && integer <= int.MaxValue:
                converted = (int)integer;
                return true;
            case double number when double.IsFinite(number) && number == Math.Truncate(number) && number >= int.MinValue && number <= int.MaxValue:
                converted = (int)number;
                return true;
            case string text when int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed):
                converted = parsed;
                return true;
            default:
                return false;
        }
    }

    private static bool TryBoolean(object value, out object? converted)
    {
        converted = null;
        if (value is string text && bool.TryParse(text.Trim(), out var parsed))
        {
            converted = parsed;
            return true;
        }

        return false;
    }
}
