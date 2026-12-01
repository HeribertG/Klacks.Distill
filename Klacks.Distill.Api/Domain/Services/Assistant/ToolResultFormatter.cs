// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Renders executed tool calls into the delimited tool-result block that is fed back into the assistant loop as a user message.
/// Every result gets its own [Result: name] frame; the skill name and the result body are escaped against all four delimiters; a
/// result flagged as external content carries an explicit data-not-instructions notice. Ported from Klacks.Api without the
/// per-skill untrusted list (the flag travels with each result).
/// @param entries - Executed tool calls in the order the model issued them
/// @param maxToolResultChars - Per-result character cap applied after escaping
/// </summary>

using System.Text;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant;

public static class ToolResultFormatter
{
    public static string Format(IEnumerable<ToolResultEntry> entries, int maxToolResultChars)
    {
        var builder = new StringBuilder();
        builder.AppendLine(ToolResultMarkers.BlockHeader);
        foreach (var entry in entries)
        {
            var body = entry.Result is null
                ? ToolResultMarkers.EmptyResultPlaceholder
                : EscapeAndCap(entry.Result, maxToolResultChars);

            builder.Append(ToolResultMarkers.ResultOpenPrefix);
            builder.Append(ToolResultSanitizer.EscapeDelimiters(entry.Name));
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

    public static string EscapeAndCap(string result, int maxToolResultChars)
    {
        var escaped = ToolResultSanitizer.EscapeDelimiters(result);
        if (escaped.Length <= maxToolResultChars)
        {
            return escaped;
        }

        return escaped[..maxToolResultChars] + string.Format(ToolResultMarkers.TruncationNoticeFormat, escaped.Length, maxToolResultChars);
    }
}
