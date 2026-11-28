// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one rule, for every chat reader, on whether the source still answered after a read, so that the re-read of the same pass may
/// ask it again: only no error and the warnings that leave the source usable (<see cref="SourceAccountErrors.SlackMissingScope"/>,
/// <see cref="SourceAccountErrors.SlackSearchUnavailable"/>, <see cref="SourceAccountErrors.TelegramListIncomplete"/>) say yes. Every stop of the Slack or the Telegram reader and any value this
/// rule does not name say no (fail closed), so a new reader's error values cannot slip through as "usable".
/// </summary>
internal static class ChatReadErrors
{
    private static readonly HashSet<string> UsableWarnings = new(StringComparer.Ordinal)
    {
        SourceAccountErrors.SlackMissingScope,
        SourceAccountErrors.SlackSearchUnavailable,
        SourceAccountErrors.TelegramListIncomplete,
    };

    internal static bool LeavesSourceUsable(string? lastError) => lastError is null || UsableWarnings.Contains(lastError);
}
