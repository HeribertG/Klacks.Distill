// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Puts text of a message into a prompt data block: header fields are cleaned to one bounded line and every closing tag
/// of the block is neutralised, so a mail can never end the block early.
/// </summary>
internal static class PromptFields
{
    internal const string BlockEnd = "</message>";

    private const string BlockEndStart = "</message";
    private const string NeutralisedBlockEndStart = "< /message";

    internal static string Header(string text, int maxLength) =>
        Neutralise(TextSanitizer.Clean(text, maxLength, allowLineBreaks: false));

    internal static string Neutralise(string text) =>
        text.Replace(BlockEndStart, NeutralisedBlockEndStart, StringComparison.OrdinalIgnoreCase);
}
