// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using WTelegram;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// Replaces the library's console logger, which is process-wide (design 5.3, T0 result R10, Amendment B item 6). The library's text is
/// never passed on: it can hold peers, phone numbers, payload dumps and Telegram's error texts. A line below Error is dropped (the
/// library logs every client construction and every session renewal, at Debug and Warning); an Error or worse becomes one fixed line
/// that names the level only. Installed once at start-up, before any client exists.
/// </summary>
public static class TelegramLogSink
{
    public const string CategoryName = "Klacks.Distill.Api.Infrastructure.Telegram.Library";
    public const string ProblemTemplate = "Telegram library reported a problem (level {Level})";

    /// <param name="logger">Receives the fixed line</param>
    public static void Install(ILogger logger) =>
        Helpers.Log = (level, _) =>
        {
            if (level >= (int)LogLevel.Error)
            {
                logger.LogWarning(ProblemTemplate, level);
            }
        };
}
