// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// A Telegram error answer as the library logs it at Error level, in exactly one shape: an arrow, "RpcError", the numeric code, the
/// upper-case name Telegram gave the error (letters, digits and underscores only) and the library's short message number. Only that whole
/// line is accepted; anything more or less (a phone number, a hash, an exception dump, a second line) is not an error answer, so nothing
/// of it passes. The message number is dropped.
/// </summary>
/// <param name="Code">Telegram's numeric error code, for example 401</param>
/// <param name="Name">Telegram's name of the error, for example AUTH_KEY_UNREGISTERED</param>
public sealed partial record TelegramLibraryErrorAnswer(int Code, string Name)
{
    private const string LinePattern = @"\A[ ]*→ RpcError[ ]+(?<code>-?[0-9]{1,5})[ ]+(?<name>[A-Z][A-Z0-9_]{0,63})[ ]+#[0-9A-F]{4}\z";
    private const string CodeGroup = "code";
    private const string NameGroup = "name";
    private const int MatchTimeoutMilliseconds = 100;

    /// <param name="text">The library's text of one log line</param>
    /// <param name="answer">The code and the name when the line is exactly an error answer</param>
    public static bool TryParse(string? text, [NotNullWhen(true)] out TelegramLibraryErrorAnswer? answer)
    {
        answer = null;
        if (text is null)
        {
            return false;
        }

        Match match;
        try
        {
            match = Line().Match(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }

        if (!match.Success)
        {
            return false;
        }

        answer = new TelegramLibraryErrorAnswer(
            int.Parse(match.Groups[CodeGroup].ValueSpan, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture),
            match.Groups[NameGroup].Value);
        return true;
    }

    [GeneratedRegex(LinePattern, RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
    private static partial Regex Line();
}
