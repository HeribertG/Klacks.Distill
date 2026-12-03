// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one rule, for every chat reader, on whether the source still answered after a read, so that the re-read of the same pass may
/// ask it again: only no error and the warnings that leave the source usable (<see cref="SourceAccountErrors.SlackMissingScope"/>,
/// <see cref="SourceAccountErrors.SlackSearchUnavailable"/>, <see cref="SourceAccountErrors.TelegramListIncomplete"/>) say yes. Every stop of the Slack, the Telegram, the Mastodon, the Hacker News, the Discourse or the Misskey reader and any value this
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

    /// <summary>
    /// The error an account of this kind shows when the time budget of its pass ends the re-read; a kind without a chat reader gets
    /// <see cref="SourceAccountErrors.UnsupportedSourceKind"/>.
    /// </summary>
    internal static string TimeLimitFor(SourceKind kind) => kind switch
    {
        SourceKind.Slack => SourceAccountErrors.SlackRateLimited,
        SourceKind.Telegram => SourceAccountErrors.TelegramTimeLimit,
        SourceKind.Mastodon => SourceAccountErrors.MastodonTimeLimit,
        SourceKind.HackerNews => SourceAccountErrors.HackerNewsTimeLimit,
        SourceKind.Discourse => SourceAccountErrors.DiscourseTimeLimit,
        SourceKind.Misskey => SourceAccountErrors.MisskeyTimeLimit,
        _ => SourceAccountErrors.UnsupportedSourceKind,
    };
}
