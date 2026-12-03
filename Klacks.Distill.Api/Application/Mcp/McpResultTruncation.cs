// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// Cuts the text of a tool result to <see cref="AssistantDefaults.MaxToolResultChars"/> characters and appends the fixed notice
/// <see cref="McpServerTexts.Truncated"/>. The cut never leaves half of a surrogate pair behind. A text within the limit is returned as
/// it is.
/// </summary>
public static class McpResultTruncation
{
    /// <param name="text">The rendered result</param>
    /// <param name="truncated">True when the text was cut</param>
    public static string Cut(string text, out bool truncated)
    {
        truncated = text.Length > AssistantDefaults.MaxToolResultChars;
        if (!truncated)
        {
            return text;
        }

        var length = AssistantDefaults.MaxToolResultChars;
        if (char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }

        return text[..length] + McpServerTexts.Truncated;
    }
}
