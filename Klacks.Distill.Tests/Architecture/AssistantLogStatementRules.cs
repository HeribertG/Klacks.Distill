// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The source rule of <see cref="AssistantLogStatementGuardTests"/>: what in a log call or another output call of the assistant's
/// code could carry message content, a parameter, a result, a reply or the text of an exception. A log call is read from its
/// <c>.Log...(</c> to its matching closing parenthesis, over any number of lines, with string and character literals skipped as units.
/// </summary>
internal static partial class AssistantLogStatementRules
{
    private const char Blank = ' ';
    private const char LineBreak = '\n';
    private const char Quote = '"';
    private const char Apostrophe = '\'';
    private const char Backslash = '\\';
    private const char Verbatim = '@';
    private const char Interpolation = '$';
    private const string BlankedString = "\"\"";
    private const string AllowedTypeName = "TYPE";
    private const int RawQuoteCount = 3;
    private const int FirstArgument = 0;

    internal static IReadOnlyList<string> Violations(string source)
    {
        var found = new List<string>();
        var withStrings = Blanked(source, blankStrings: false);
        foreach (Match call in LogCall().Matches(withStrings))
        {
            var open = call.Index + call.Length - 1;
            var close = MatchingParenthesis(withStrings, open);
            var text = withStrings[(open + 1)..close];
            var line = LineOf(withStrings, call.Index);
            foreach (var violation in CallViolations(text))
            {
                found.Add($"line {line}: {violation}");
            }
        }

        var withoutStrings = Blanked(source, blankStrings: true);
        foreach (Match output in OutputCall().Matches(withoutStrings))
        {
            found.Add($"line {LineOf(withoutStrings, output.Index)}: output outside the logger ({output.Value.TrimEnd('(', Blank)})");
        }

        return found;
    }

    internal static int LogCallCount(string source) => LogCall().Matches(Blanked(source, blankStrings: false)).Count;

    private static List<string> CallViolations(string text)
    {
        var found = new List<string>();
        var arguments = SplitArguments(text);
        var first = arguments.Count > FirstArgument ? arguments[FirstArgument].TrimStart() : string.Empty;
        if (first.StartsWith(Interpolation) || first.StartsWith($"{Verbatim}{Interpolation}", StringComparison.Ordinal))
        {
            found.Add("interpolated template");
        }
        else if (!first.StartsWith(Quote) && !first.StartsWith($"{Verbatim}{Quote}", StringComparison.Ordinal))
        {
            found.Add("the template is not a string literal (a first argument that is an exception or a variable)");
        }

        if (text.Contains($"{Interpolation}{Quote}", StringComparison.Ordinal) || text.Contains($"{Interpolation}{Verbatim}{Quote}", StringComparison.Ordinal))
        {
            found.Add("interpolated template");
        }

        var code = StringLiteral().Replace(text, BlankedString);
        code = AllowedTypeNameForm().Replace(code, AllowedTypeName);
        if (ExceptionIdentifier().IsMatch(code))
        {
            found.Add("an exception is passed to the log call (only its type name is allowed)");
        }

        if (ExceptionText().IsMatch(code))
        {
            found.Add("the text of an exception is read for the log call");
        }

        foreach (Match content in ContentVariable().Matches(code))
        {
            if (!ScalarMember().IsMatch(content.Groups["chain"].Value))
            {
                found.Add($"content variable '{content.Groups["root"].Value}' in the log call");
            }
        }

        return found.Distinct().ToList();
    }

    private static List<string> SplitArguments(string text)
    {
        var arguments = new List<string>();
        var depth = 0;
        var start = 0;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == Quote || character == Apostrophe)
            {
                index = EndOfLiteral(text, index) - 1;
                continue;
            }

            depth += character is '(' or '[' or '{' ? 1 : character is ')' or ']' or '}' ? -1 : 0;
            if (character == ',' && depth == 0)
            {
                arguments.Add(text[start..index]);
                start = index + 1;
            }
        }

        arguments.Add(text[start..]);
        return arguments;
    }

    private static int MatchingParenthesis(string text, int open)
    {
        var depth = 0;
        for (var index = open; index < text.Length; index++)
        {
            var character = text[index];
            if (character == Quote || character == Apostrophe)
            {
                index = EndOfLiteral(text, index) - 1;
                continue;
            }

            depth += character == '(' ? 1 : character == ')' ? -1 : 0;
            if (depth == 0)
            {
                return index;
            }
        }

        return text.Length - 1;
    }

    private static int EndOfLiteral(string text, int start)
    {
        var opener = text[start];
        if (opener == Quote)
        {
            var quotes = 1;
            while (start + quotes < text.Length && text[start + quotes] == Quote)
            {
                quotes++;
            }

            if (quotes >= RawQuoteCount)
            {
                var end = text.IndexOf(new string(Quote, quotes), start + quotes, StringComparison.Ordinal);
                return end < 0 ? text.Length : end + quotes;
            }

            var verbatim = start > 0 && text[start - 1] == Verbatim;
            for (var index = start + 1; index < text.Length; index++)
            {
                if (!verbatim && text[index] == Backslash)
                {
                    index++;
                }
                else if (text[index] == Quote && !(verbatim && index + 1 < text.Length && text[index + 1] == Quote))
                {
                    return index + 1;
                }
                else if (text[index] == Quote)
                {
                    index++;
                }
            }

            return text.Length;
        }

        for (var index = start + 1; index < text.Length; index++)
        {
            if (text[index] == Backslash)
            {
                index++;
            }
            else if (text[index] == Apostrophe)
            {
                return index + 1;
            }
        }

        return text.Length;
    }

    private static string Blanked(string source, bool blankStrings) =>
        NonCode().Replace(
            source,
            match => blankStrings || match.Groups["line"].Success || match.Groups["block"].Success
                ? new string(match.Value.Select(character => character == LineBreak ? LineBreak : Blank).ToArray())
                : match.Value);

    private static int LineOf(string text, int index) => 1 + text.Take(index).Count(character => character == LineBreak);

    [GeneratedRegex("""
        (?<raw>(?<quotes>"{3,})[\s\S]*?\k<quotes>)
        |(?<verbatim>[$@]{1,2}"(?:[^"]|"")*")
        |(?<string>"(?:[^"\\\n]|\\.)*")
        |(?<char>'(?:[^'\\\n]|\\.)')
        |(?<line>//[^\n]*)
        |(?<block>/\*[\s\S]*?\*/)
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex NonCode();

    [GeneratedRegex(@"\.\s*Log(?:Trace|Debug|Information|Warning|Error|Critical)?\s*\(")]
    private static partial Regex LogCall();

    [GeneratedRegex(@"\b(?:Console\s*\.\s*\w+|Debug\s*\.\s*(?:Write|Print|Fail)\w*|Trace\s*\.\s*\w+)\s*\(")]
    private static partial Regex OutputCall();

    [GeneratedRegex(""""(?:"{3,}[\s\S]*?"{3,})|(?:[$@]{1,2}"(?:[^"]|"")*")|(?:"(?:[^"\\\n]|\\.)*")"""")]
    private static partial Regex StringLiteral();

    [GeneratedRegex(@"\w+(?:\??\.\w+)*\??\.GetType\(\)\.Name")]
    private static partial Regex AllowedTypeNameForm();

    [GeneratedRegex(@"(?<![\w.])(?:ex|exception|e|err|error|failure|inner)\b")]
    private static partial Regex ExceptionIdentifier();

    [GeneratedRegex(@"\.\s*(?:Message|StackTrace|InnerException)\b|(?<![\w.])(?:ex|exception|e|err|error|failure|inner\w*)\s*\??\.\s*ToString\s*\(")]
    private static partial Regex ExceptionText();

    [GeneratedRegex(
        @"(?<![\w.])(?<root>message|text|content|gist|result|results|arguments|args|argsString|parameters|subject|sender|topic|body|reply|answer|prompt|payload|json|token|tokens|functionName|toolName|question|history|note|notes|summary|response|output)(?<chain>(?:\s*\??\.\s*\w+(?:\([^()]*\))?)*)(?!\w)",
        RegexOptions.IgnoreCase)]
    private static partial Regex ContentVariable();

    [GeneratedRegex(@"(?:\.\s*(?:Success|Count|Length|Rounds|Code|StatusCode)|\.\s*LengthForLog\(\))\s*$")]
    private static partial Regex ScalarMember();
}
