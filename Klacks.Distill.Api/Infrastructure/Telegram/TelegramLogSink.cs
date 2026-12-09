// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using WTelegram;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Replaces the library's console logger, which is process-wide (design 5.3, T0 result R10, Amendment B item 6). The library's text is
/// never passed on: it can hold peers, phone numbers, payload dumps and Telegram's error texts. A line below Error is dropped (the
/// library logs every client construction and every session renewal, at Debug and Warning); an Error or worse becomes one fixed line
/// that names the level only, except the library's exact line of a Telegram error answer (<see cref="TelegramLibraryErrorAnswer"/>),
/// whose numeric code and upper-case name are added as fields. Installed once at start-up, before any client exists.
/// </summary>
public static class TelegramLogSink
{
    public const string CategoryName = "Klacks.Distill.Api.Infrastructure.Telegram.Library";
    public const string ProblemTemplate = "Telegram library reported a problem (level {Level})";
    public const string ErrorAnswerTemplate = "Telegram library reported a problem (level {Level}): Telegram answered {ErrorCode} {ErrorName}";

    /// <param name="logger">Receives the fixed line</param>
    public static void Install(ILogger logger) =>
        Helpers.Log = (level, text) =>
        {
            if (level < (int)LogLevel.Error)
            {
                return;
            }

            if (TelegramLibraryErrorAnswer.TryParse(text, out var answer))
            {
                logger.LogWarning(ErrorAnswerTemplate, level, answer.Code, answer.Name);
                return;
            }

            logger.LogWarning(ProblemTemplate, level);
        };
}
