// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Writes the short, Distill-rendered form of one skill call that the model sees in the frame header of its result and in the list of
/// calls of its round, for example <c>list_notes(state=open, received_on=2026-12-02)</c>. Only declared parameters appear, in declared
/// order, and only values Distill re-renders from a checked shape: a listed enum value, an integer, a boolean, an ISO date or an id.
/// Any other string (free text such as the words of a search) appears as its word count, a value of the wrong shape as a fixed
/// marker, and an integer of more than six digits as a fixed marker too (a margin below the run of eight digits the masking net
/// treats as a number to hide, so a rendered value can never trip it);
/// a name the model chose that the skill does not declare never appears. So no text of the owner, a note or the model lands
/// in a header. A call without arguments has no summary (the empty string).
/// @param parameters - The parameters the skill declares
/// @param arguments - The arguments of the call as the model sent them
/// </summary>

using System.Globalization;
using System.Text;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Assistant;

internal static class AssistantCallSummary
{
    private const string Open = "(";
    private const string Close = ")";
    private const string Assignment = "=";
    private const string Separator = ", ";
    private const string WordsFormat = "<{0} words>";
    private const string InvalidValue = "<invalid>";
    private const string IdsFormat = "<{0} ids>";
    private const string LargeNumber = "<large number>";
    private const int MaxRenderedInteger = 999_999;
    private const string TrueText = "true";
    private const string FalseText = "false";

    internal static string Arguments(IReadOnlyList<SkillParameter> parameters, IReadOnlyDictionary<string, object> arguments)
    {
        var builder = new StringBuilder();
        var first = true;
        foreach (var parameter in parameters)
        {
            if (!arguments.TryGetValue(parameter.Name, out var raw) || SkillParameterValueUnwrapper.Unwrap(raw) is not { } value)
            {
                continue;
            }

            if (parameter.Type == SkillParameterType.IdList)
            {
                value = AssistantIdListReader.TryRead(raw, out var ids)
                    ? string.Format(CultureInfo.InvariantCulture, IdsFormat, ids.Count)
                    : InvalidValue;
            }

            if (!first)
            {
                builder.Append(Separator);
            }

            first = false;
            builder.Append(parameter.Name).Append(Assignment).Append(Render(parameter, value));
        }

        return builder.Length == 0 ? string.Empty : builder.Insert(0, Open).Append(Close).ToString();
    }

    private static string Render(SkillParameter parameter, object value) => parameter.Type switch
    {
        SkillParameterType.IdList => (string)value,
        SkillParameterType.Enum => parameter.EnumValues?.FirstOrDefault(entry =>
            value is string text && string.Equals(entry, text.Trim(), StringComparison.OrdinalIgnoreCase)) ?? InvalidValue,
        SkillParameterType.Integer => SkillParameterConverter.TryConvert(typeof(int), value, out var integer) && integer is int number
            ? Math.Abs((long)number) <= MaxRenderedInteger ? number.ToString(CultureInfo.InvariantCulture) : LargeNumber
            : InvalidValue,
        SkillParameterType.Boolean => SkillParameterConverter.TryConvert(typeof(bool), value, out var flag) && flag is bool state
            ? state ? TrueText : FalseText
            : InvalidValue,
        SkillParameterType.Date => value is string text && SkillParameterConverter.TryConvert(typeof(DateOnly), text.Trim(), out var day) && day is DateOnly date
            ? date.ToString(AssistantSkillConstants.IsoDateFormat, CultureInfo.InvariantCulture)
            : InvalidValue,
        _ => RenderText(value),
    };

    private static string RenderText(object value)
    {
        if (value is not string text)
        {
            return InvalidValue;
        }

        return Guid.TryParse(text.Trim(), out var id)
            ? id.ToString()
            : string.Format(CultureInfo.InvariantCulture, WordsFormat, text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length);
    }
}
