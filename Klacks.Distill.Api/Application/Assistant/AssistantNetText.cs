// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Prepares a message of the final request for the detection net of the provider decorator: it takes away what Distill wrote itself and
/// what looks like a value but is none, so only text that went through the masking is looked at, and a sender who happens to be named
/// like one of Distill's own words cannot make every request fail. Removed are the knowledge frame (its text is Distill's own and is
/// never masked; its header may carry the summary of the call's arguments), the fixed words of the result frames and of the stand-in message, the names of the skills, the keys of the JSON
/// objects of a result, the words of the released enums when they stand as a quoted value (a platform, a kind, a state: Distill's own
/// words, which a sender may be named like), the empty-result word and the truncation notice, and ids (a random id can contain a run of digits that looks
/// like a number). Foreign text cannot forge the knowledge frame or a key: the formatter escapes its markers wherever they occur
/// inside a result, and a quote inside a JSON string value is escaped, so only a real key is followed by a colon.
/// @param text - One message of the request
/// </summary>

using System.Text;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant;

internal static partial class AssistantNetText
{
    private static readonly string[] FixedWords =
    [
        ToolResultMarkers.UntrustedContentNotice,
        ToolResultMarkers.ResultUntrustedFlag,
        ToolResultMarkers.BlockHeader,
        ToolResultMarkers.BlockFooter,
        ToolResultMarkers.ResultOpenPrefix,
        ToolResultMarkers.ResultClose,
        ToolResultMarkers.EscapedMarkerReplacement,
        AssistantSystemPrompt.CallListPrefix,
        AssistantSystemPrompt.UnknownSkillName,
        ..typeof(AssistantSkillNames).GetFields().Select(field => (string)field.GetRawConstantValue()!),
        ..typeof(AssistantActionResults).GetFields().Select(field => (string)field.GetRawConstantValue()!),
    ];

    internal static readonly Type[] ReleasedEnums =
    [
        typeof(MessagePlatform), typeof(SourceKind), typeof(SourceProcessingMode), typeof(PipelinePassOutcome),
        typeof(MessageFailureReason), typeof(NoteKind), typeof(NoteState),
    ];

    private static readonly Regex ReleasedEnumValue = new(
        "\"(?:" + string.Join('|', ReleasedEnums.SelectMany(Enum.GetNames).Distinct().Select(Regex.Escape)) + ")\"",
        RegexOptions.CultureInvariant);

    private static readonly Regex KnowledgeFrame = new(
        Regex.Escape(ToolResultMarkers.ResultOpenPrefix + AssistantSkillNames.ExplainDistill) + @"(?:\([^\]\r\n]*\))?"
        + Regex.Escape(ToolResultMarkers.ResultOpenSuffix) + ".*?" + Regex.Escape(ToolResultMarkers.ResultClose),
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static readonly Regex TruncationNotice = new(
        Regex.Escape(ToolResultMarkers.TruncationNoticeFormat.Trim()).Replace(@"\{0}", @"\d+").Replace(@"\{1}", @"\d+"),
        RegexOptions.CultureInvariant);

    private static readonly Regex EmptyResult = new(
        "^" + Regex.Escape(ToolResultMarkers.EmptyResultPlaceholder) + "$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    internal static string Prepare(string text)
    {
        var builder = new StringBuilder(KnowledgeFrame.Replace(text, string.Empty));
        foreach (var word in FixedWords)
        {
            builder.Replace(word, string.Empty);
        }

        var prepared = TruncationNotice.Replace(EmptyResult.Replace(builder.ToString(), string.Empty), string.Empty);
        return ReleasedEnumValue.Replace(JsonKey().Replace(IdPattern().Replace(prepared, string.Empty), string.Empty), string.Empty);
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}", RegexOptions.CultureInvariant)]
    internal static partial Regex IdPattern();

    [GeneratedRegex(@"(?<!\\)""[A-Za-z0-9_]+""\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex JsonKey();
}
