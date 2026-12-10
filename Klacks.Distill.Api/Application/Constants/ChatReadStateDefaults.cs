// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The limits of the chat read-state check (feature F37): only notes of messages received within <see cref="CheckDays"/> days are
/// checked, at most <see cref="MaxCandidatesPerPass"/> per Telegram or Slack account and pass (newest first). A recheck on the owner's
/// return asks the source at most <see cref="RecheckTimeoutSeconds"/> seconds.
/// </summary>
public static class ChatReadStateDefaults
{
    public const int CheckDays = 14;
    public const int MaxCandidatesPerPass = 200;
    public const int RecheckTimeoutSeconds = 30;
}
