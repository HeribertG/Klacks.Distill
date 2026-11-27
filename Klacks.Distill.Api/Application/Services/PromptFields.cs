// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Puts text of a message into a prompt data block: header fields are cleaned to one bounded line and every closing tag
/// of the block is neutralised, so a mail can never end the block early. A chat prompt also neutralises the closing tag of its
/// context block (<see cref="NeutraliseChat"/>).
/// </summary>
internal static class PromptFields
{
    internal const string BlockEnd = "</message>";
    internal const string ContextBlockEnd = "</context>";

    private const string BlockEndStart = "</message";
    private const string NeutralisedBlockEndStart = "< /message";
    private const string ContextEndStart = "</context";
    private const string NeutralisedContextEndStart = "< /context";

    internal static string Header(string text, int maxLength) =>
        Neutralise(TextSanitizer.Clean(text, maxLength, allowLineBreaks: false));

    internal static string Neutralise(string text) =>
        text.Replace(BlockEndStart, NeutralisedBlockEndStart, StringComparison.OrdinalIgnoreCase);

    internal static string NeutraliseChat(string text) =>
        Neutralise(text).Replace(ContextEndStart, NeutralisedContextEndStart, StringComparison.OrdinalIgnoreCase);
}
