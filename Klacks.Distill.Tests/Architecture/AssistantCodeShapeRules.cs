// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.RegularExpressions;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The two source rules of <see cref="AssistantCodeShapeGuardTests"/>: the names of the top-level types a file declares, and the
/// lines that hold a numeric literal other than 0 and 1 outside a <c>const</c> or <c>static readonly</c> declaration (an enum file
/// is skipped). Strings (regular, verbatim, raw, also over several lines), characters and comments are blanked out first, keeping
/// the line breaks, so a number inside a prompt text is not a number.
/// </summary>
internal static partial class AssistantCodeShapeRules
{
    private const char Blank = ' ';
    private const char LineBreak = '\n';
    private const string NameGroup = "name";
    private const string Zero = "0";
    private const string One = "1";

    internal static IReadOnlyList<string> TopLevelTypeNames(string source) =>
        TopLevelType().Matches(Blanked(source)).Select(match => match.Groups[NameGroup].Value).ToList();

    internal static IReadOnlyList<int> MagicNumberLines(string source)
    {
        var code = Blanked(source);
        if (EnumDeclaration().IsMatch(code))
        {
            return [];
        }

        var exempt = ConstantRanges(code);
        return NumericLiteral().Matches(code)
            .Where(match => !IsZeroOrOne(match.Value) && !exempt.Any(range => match.Index >= range.Start && match.Index < range.End))
            .Select(match => 1 + code.Take(match.Index).Count(character => character == LineBreak))
            .Distinct()
            .ToList();
    }

    private static string Blanked(string source) =>
        NonCode().Replace(source, match => new string(match.Value.Select(character => character == LineBreak ? LineBreak : Blank).ToArray()));

    private static List<(int Start, int End)> ConstantRanges(string code)
    {
        var ranges = new List<(int, int)>();
        foreach (Match declaration in ConstantKeyword().Matches(code))
        {
            var depth = 0;
            var end = declaration.Index;
            while (end < code.Length)
            {
                var character = code[end];
                depth += character is '(' or '[' or '{' ? 1 : character is ')' or ']' or '}' ? -1 : 0;
                if (character == ';' && depth <= 0)
                {
                    break;
                }

                end++;
            }

            ranges.Add((declaration.Index, end));
        }

        return ranges;
    }

    private static bool IsZeroOrOne(string literal)
    {
        var digits = literal.Replace("_", string.Empty, StringComparison.Ordinal);
        if (digits.Length > 2 && digits[0] == '0' && digits[1] is 'x' or 'X' or 'b' or 'B')
        {
            return digits[2..].TrimEnd('u', 'U', 'l', 'L').TrimStart('0') is "" or One;
        }

        return digits.TrimEnd('u', 'U', 'l', 'L', 'f', 'F', 'd', 'D', 'm', 'M') is Zero or One;
    }

    [GeneratedRegex("""
        (?<raw>(?<quotes>"{3,})[\s\S]*?\k<quotes>)
        |(?<verbatim>[$@]{1,2}"(?:[^"]|"")*")
        |(?<string>"(?:[^"\\\n]|\\.)*")
        |(?<char>'(?:[^'\\\n]|\\.)')
        |(?<line>//[^\n]*)
        |(?<block>/\*[\s\S]*?\*/)
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex NonCode();

    [GeneratedRegex(@"^(?:public |internal |file )?(?:sealed |static |abstract |partial |readonly |unsafe )*(?:class|interface|record(?:\s+(?:struct|class))?|struct|enum)\s+(?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex TopLevelType();

    [GeneratedRegex(@"^(?:public |internal |file )?(?:sealed |static |abstract |partial |readonly )*enum\s+\w+", RegexOptions.Multiline)]
    private static partial Regex EnumDeclaration();

    [GeneratedRegex(@"\bconst\b|\bstatic\s+readonly\b")]
    private static partial Regex ConstantKeyword();

    [GeneratedRegex(@"(?<!\w)(?<!\d\.)(?:0[xX][0-9A-Fa-f_]+|0[bB][01_]+|\d[\d_]*(?:\.\d+)?(?:[eE][+-]?\d+)?)(?:[uU][lL]?|[lL][uU]?|[fFdDmM])?(?!\w)(?!\.\d)")]
    private static partial Regex NumericLiteral();
}
