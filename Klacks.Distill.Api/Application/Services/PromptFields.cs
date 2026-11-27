// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one place where text of a message is made safe for a prompt data block, shared by the mail, the chat and the bulk prompt. Every
/// untrusted field (body, context text, names, address, subject, conversation label) loses its format characters except the zero-width
/// non-joiner and joiner, and every opening or closing form of a data-block tag (<see cref="DataBlockTagNames"/>, any letter case, with
/// optional white space, a slash and attributes) has its <c>&lt;</c> replaced by <see cref="NeutralisedTagStart"/>, so no text can
/// open or end a block. In the body and in a context text, a line that begins (after optional white space) with one of the prompts'
/// own header labels (<see cref="HeaderLabels"/>, any letter case, white space before the colon allowed) gets <see cref="QuoteMarker"/>
/// in front, so it can never pass for a header line; lines are split at a line feed, a carriage return, U+2028 and U+2029. The writers
/// of the prompts take their tags and labels from here, so writer and neutraliser use the same list.
/// </summary>
internal static class PromptFields
{
    internal const string BlockStart = "<message>";
    internal const string BlockEnd = "</message>";
    internal const string ContextBlockStart = "<context>";
    internal const string ContextBlockEnd = "</context>";

    internal const string FromLabel = "From:";
    internal const string SenderTypeLabel = "Sender type:";
    internal const string WhereLabel = "Where:";
    internal const string SubjectLabel = "Subject:";
    internal const string ReceivedLabel = "Received:";
    internal const string PlatformLabel = "Platform:";

    internal const string QuoteMarker = "> ";
    internal const string NeutralisedTagStart = "‹";

    internal static readonly IReadOnlyList<string> DataBlockTagNames = ["message", "context"];

    internal static readonly IReadOnlyList<string> HeaderLabels =
        [FromLabel, SenderTypeLabel, WhereLabel, SubjectLabel, ReceivedLabel, PlatformLabel];

    private const string LabelColon = ":";
    private const char AlternativeSeparator = '|';
    private const char WordSeparator = ' ';
    private const char OneOrMore = '+';
    private const string InvisibleInWord = @"\p{Cf}*";
    private const string SpaceWithinLine = @"[\s\p{Cf}-[\r\n\p{Zl}\p{Zp}]]";
    private const RegexOptions PatternOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Regex TagStart = new(
        @"<(?=[\s\p{Cf}]*/?[\s\p{Cf}]*(?:" + Alternatives(DataBlockTagNames) + @")(?![\p{L}\p{N}_-]))", PatternOptions);

    private static readonly Regex HeaderLikeLine = new(
        @"(?<=^|[\r\n\p{Zl}\p{Zp}])(?=" + SpaceWithinLine + "*(?:"
        + Alternatives(HeaderLabels.Select(label => label[..^LabelColon.Length]).ToList())
        + ")" + SpaceWithinLine + "*" + LabelColon + ")",
        PatternOptions);

    internal static string Header(string text, int maxLength) =>
        Neutralise(TextSanitizer.Clean(text, maxLength, allowLineBreaks: false));

    internal static string Neutralise(string text) =>
        TagStart.Replace(TextSanitizer.RemoveFormatCharacters(text), NeutralisedTagStart);

    internal static string Body(string text) => HeaderLikeLine.Replace(Neutralise(text), QuoteMarker);

    private static string Alternatives(IReadOnlyList<string> words) => string.Join(AlternativeSeparator, words.Select(Fuzzy));

    private static string Fuzzy(string word)
    {
        var pattern = new StringBuilder();
        foreach (var part in word.Split(WordSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (pattern.Length > 0)
            {
                pattern.Append(SpaceWithinLine).Append(OneOrMore);
            }

            foreach (var character in part)
            {
                pattern.Append(Regex.Escape(character.ToString())).Append(InvisibleInWord);
            }
        }

        return pattern.ToString();
    }
}
