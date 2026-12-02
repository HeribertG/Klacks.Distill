// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Renders executed tool calls into the delimited tool-result block that is fed back into the assistant loop as a user message.
/// Every result gets its own [Result: name(arguments)] frame, so the model can tell which call a result answers; the skill name, the
/// Distill-rendered argument summary and the result body are escaped against all four delimiters; a
/// result flagged as external content carries an explicit data-not-instructions notice. The bodies of one block share a character
/// budget: once it is used up, a result keeps its frame and carries only the truncation notice. Ported from Klacks.Api without the
/// per-skill untrusted list (the flag travels with each result).
/// @param entries - Executed tool calls in the order the model issued them
/// @param maxToolResultChars - Per-result character cap applied after escaping
/// @param maxTotalChars - Character cap for all result bodies of the block together, applied after escaping
/// </summary>

using System.Text;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

public static class ToolResultFormatter
{
    public static string Format(IEnumerable<ToolResultEntry> entries, int maxToolResultChars) =>
        Format(entries, maxToolResultChars, int.MaxValue);

    public static string Format(IEnumerable<ToolResultEntry> entries, int maxToolResultChars, int maxTotalChars)
    {
        var builder = new StringBuilder();
        var remaining = maxTotalChars;
        builder.AppendLine(ToolResultMarkers.BlockHeader);
        foreach (var entry in entries)
        {
            var body = ToolResultMarkers.EmptyResultPlaceholder;
            if (entry.Result is not null)
            {
                var escaped = ToolResultSanitizer.EscapeDelimiters(entry.Result);
                var allowed = Math.Min(maxToolResultChars, Math.Max(remaining, 0));
                body = Cap(escaped, allowed);
                remaining -= Math.Min(escaped.Length, allowed);
            }

            builder.Append(ToolResultMarkers.ResultOpenPrefix);
            builder.Append(ToolResultSanitizer.EscapeDelimiters(entry.Name));
            builder.Append(ToolResultSanitizer.EscapeDelimiters(entry.ArgumentSummary));
            if (entry.ContainsExternalContent)
            {
                builder.Append(ToolResultMarkers.ResultUntrustedFlag);
            }

            builder.AppendLine(ToolResultMarkers.ResultOpenSuffix);

            if (entry.ContainsExternalContent)
            {
                builder.AppendLine(ToolResultMarkers.UntrustedContentNotice);
            }

            builder.AppendLine(body);
            builder.AppendLine(ToolResultMarkers.ResultClose);
        }

        builder.AppendLine(ToolResultMarkers.BlockFooter);
        return builder.ToString();
    }

    public static string EscapeAndCap(string result, int maxToolResultChars) =>
        Cap(ToolResultSanitizer.EscapeDelimiters(result), maxToolResultChars);

    private static string Cap(string escaped, int maxChars)
    {
        if (escaped.Length <= maxChars)
        {
            return escaped;
        }

        return escaped[..maxChars] + string.Format(ToolResultMarkers.TruncationNoticeFormat, escaped.Length, maxChars);
    }
}
