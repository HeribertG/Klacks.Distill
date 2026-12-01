// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The return path for a streamed answer. Content chunks come out with their real values restored, except a tail that could still grow
/// into a token ("N", "NAME-00", a complete "NAME-0003" that a "-1" or an "s" may still follow): it is held back, at most
/// <see cref="PseudonymDefaults.MaxHoldbackChars"/> characters, and released when the next characters decide it or at the end. The
/// last character released stays as context, so a letter in front of a chunk boundary still blocks a token exactly as in the whole
/// text. A tool-call marker releases the held text first and then passes unchanged; the arguments of a call are restored after the
/// call is assembled. Any chunking gives the text that restoring the whole answer gives.
/// @param map - The pseudonyms of this turn
/// </summary>

using System.Text;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

public sealed class PseudonymStreamRestorer(PseudonymMap map)
{
    private readonly StringBuilder _pending = new();
    private char? _context;

    public int UnknownCount { get; private set; }

    public int PendingLength => _pending.Length;

    public IEnumerable<string> Push(string token)
    {
        var output = new List<string>();
        if (token.StartsWith(LLMStreamingTokens.ToolCallPrefix, StringComparison.Ordinal)
            || string.Equals(token, LLMStreamingTokens.ToolCallEnd, StringComparison.Ordinal))
        {
            ReleaseAll(output);
            output.Add(token);
            return output;
        }

        _pending.Append(token);
        var text = _pending.ToString();
        var hold = HoldbackStart(text);
        if (hold > 0)
        {
            output.Add(Restore(text[..hold]));
        }

        _pending.Clear().Append(text, hold, text.Length - hold);
        return output;
    }

    public IEnumerable<string> Flush()
    {
        var output = new List<string>();
        ReleaseAll(output);
        return output;
    }

    private void ReleaseAll(List<string> output)
    {
        if (_pending.Length == 0)
        {
            return;
        }

        output.Add(Restore(_pending.ToString()));
        _pending.Clear();
    }

    private string Restore(string segment)
    {
        var withContext = _context is { } context;
        var input = withContext ? _context + segment : segment;
        var restored = PseudonymRestorer.RestoreText(input, withContext ? 1 : 0, map, out var unknown);
        UnknownCount += unknown;
        _context = segment[^1];
        return withContext ? restored[1..] : restored;
    }

    private int HoldbackStart(string text)
    {
        for (var start = Math.Max(0, text.Length - PseudonymDefaults.MaxHoldbackChars); start < text.Length; start++)
        {
            var previous = start == 0 ? _context : text[start - 1];
            if (previous is { } before && char.IsLetterOrDigit(before))
            {
                continue;
            }

            if (CouldGrowIntoToken(text.AsSpan(start)))
            {
                return start;
            }
        }

        return text.Length;
    }

    private static bool CouldGrowIntoToken(ReadOnlySpan<char> span)
    {
        foreach (var prefix in PseudonymDefaults.AllPrefixes)
        {
            if (span.Length <= prefix.Length)
            {
                if (prefix.AsSpan().StartsWith(span, StringComparison.Ordinal))
                {
                    return true;
                }

                continue;
            }

            if (span.StartsWith(prefix.AsSpan(), StringComparison.Ordinal)
                && TailCouldGrow(span[prefix.Length..], string.Equals(prefix, PseudonymDefaults.NamePrefix, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TailCouldGrow(ReadOnlySpan<char> tail, bool isName)
    {
        if (tail[0] != PseudonymDefaults.TokenSeparator)
        {
            return false;
        }

        var index = 1;
        var digits = 0;
        while (index < tail.Length && char.IsAsciiDigit(tail[index]))
        {
            if (++digits > PseudonymDefaults.TokenDigits)
            {
                return false;
            }

            index++;
        }

        if (index == tail.Length)
        {
            return true;
        }

        if (digits < PseudonymDefaults.TokenDigits)
        {
            return false;
        }

        if (tail[index] == PseudonymDefaults.TokenSeparator)
        {
            index++;
            if (index == tail.Length)
            {
                return true;
            }

            if (!char.IsAsciiDigit(tail[index]))
            {
                return false;
            }

            index++;
            if (index == tail.Length)
            {
                return true;
            }
        }

        return isName && tail[index] == PseudonymDefaults.PossessiveEnding && index + 1 == tail.Length;
    }
}
