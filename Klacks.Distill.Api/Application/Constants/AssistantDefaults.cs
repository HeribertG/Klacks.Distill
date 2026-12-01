// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Limits of the assistant: how many items one list skill returns, how many distinct sender names feed the local masking dictionary,
/// how long a subject may be, and how its history is kept (stored length of a message, retention days, hours between two sweeps, and
/// how many messages one read of the history returns at most), and how a turn runs (model calls, history messages sent to the model,
/// longest owner message, output tokens and sampling temperature of a call, longest tool result, time limit of a turn).
/// </summary>
public static class AssistantDefaults
{
    public const int MaxListItems = 20;

    public const int MaxDictionaryNames = 5000;

    public const int MaxSubjectChars = 120;

    public const int MaxStoredChars = 8000;

    public const int HistoryRetentionDays = 30;

    public const int HistorySweepIntervalHours = 24;

    public const int MaxHistoryItemsRead = 500;

    public const int MaxRounds = 6;

    public const int MaxHistoryMessages = 10;

    public const int MaxMessageChars = 2000;

    public const char NulCharacter = '\0';

    public const int MaxOutputTokens = 1500;

    public const double Temperature = 0.2;

    public const int MaxToolResultChars = 12000;

    public const int MaxToolResultCharsPerRound = 24000;

    public const int MaxCallsPerRound = 5;

    public const int TurnTimeLimitSeconds = 180;
}
