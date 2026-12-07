// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The limits of the mail read-state check: only notes of mail received within <see cref="CheckDays"/> days are checked, at most
/// <see cref="MaxCheckUidsPerPass"/> per mailbox and pass (design D9, decision B6 of plan 1j-B).
/// </summary>
public static class MailReadStateDefaults
{
    public const int CheckDays = 14;
    public const int MaxCheckUidsPerPass = 500;
}
