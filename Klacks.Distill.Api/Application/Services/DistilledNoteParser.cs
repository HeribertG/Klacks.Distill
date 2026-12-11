// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Validates the distiller's model output. Anything that is not a complete, in-range note is rejected;
/// nothing is guessed or repaired. The briefing sentence is optional: a missing, wrong or unusable one is null and never rejects the note
/// (<see cref="BriefingSentenceRule"/>).
/// </summary>
internal static class DistilledNoteParser
{
    private const char ObjectStart = '{';
    private const char ObjectEnd = '}';
    private const string TopicField = "topic";
    private const string GistField = "gist";
    private const string ExpectedActionField = "expectedAction";
    private const string DeadlineField = "deadline";
    private const string ImportanceField = "importance";
    private const string ReasonField = "reason";
    private const string LanguageField = "language";
    private const string KindField = "kind";
    private const string BriefingField = "briefing";

    internal static bool TryParse(string content, out DistilledNote? note)
    {
        note = null;
        var start = content.IndexOf(ObjectStart);
        var end = content.LastIndexOf(ObjectEnd);
        if (start < 0 || end <= start)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(content[start..(end + 1)]);
            var root = document.RootElement;

            var topic = ReadText(root, TopicField, FieldLimits.TopicLength, allowLineBreaks: false);
            var gist = ReadText(root, GistField, FieldLimits.GistLength, allowLineBreaks: true);
            var reason = ReadText(root, ReasonField, FieldLimits.ReasonLength, allowLineBreaks: false);
            var language = ReadText(root, LanguageField, FieldLimits.LanguageLength, allowLineBreaks: false);
            if (topic is null || gist is null || reason is null || language is null)
            {
                return false;
            }

            if (!root.TryGetProperty(ImportanceField, out var importanceElement)
                || importanceElement.ValueKind != JsonValueKind.Number
                || !importanceElement.TryGetInt32(out var importance)
                || importance < DistillerDefaults.MinImportance
                || importance > DistillerDefaults.MaxImportance)
            {
                return false;
            }

            if (!TryReadDeadline(root, out var deadline) || !TryReadKind(root, out var kind))
            {
                return false;
            }

            note = new DistilledNote(
                topic, gist, ReadText(root, ExpectedActionField, FieldLimits.GistLength, allowLineBreaks: true), deadline, importance, reason, language, kind,
                ReadBriefing(root));
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? ReadText(JsonElement root, string field, int maxLength, bool allowLineBreaks)
    {
        if (!root.TryGetProperty(field, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = TextSanitizer.Clean(element.GetString()?.Trim(), maxLength, allowLineBreaks).Trim();
        return text.Length == 0 ? null : text;
    }

    private static string? ReadBriefing(JsonElement root) =>
        root.TryGetProperty(BriefingField, out var element) && element.ValueKind == JsonValueKind.String
            ? BriefingSentenceRule.Accept(element.GetString())
            : null;

    private static bool TryReadKind(JsonElement root, out NoteKind kind)
    {
        kind = default;
        if (!root.TryGetProperty(KindField, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var name = element.GetString();
        return name is not null && Enum.IsDefined(typeof(NoteKind), name) && Enum.TryParse(name, ignoreCase: false, out kind);
    }

    private static bool TryReadDeadline(JsonElement root, out DateOnly? deadline)
    {
        deadline = null;
        if (!root.TryGetProperty(DeadlineField, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String
            || !DateOnly.TryParseExact(
                element.GetString(), DistillerDefaults.DeadlineFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        deadline = parsed;
        return true;
    }
}
