// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The limits of the recheck of one mail note on the owner's return (feature F36): one recheck per note in
/// <see cref="MinSecondsPerNote"/> seconds, and at most <see cref="MaxPerWindow"/> rechecks of all notes together per rolling
/// <see cref="WindowSeconds"/> seconds, so a page that keeps losing and gaining the focus never floods a mailbox with logins. After the
/// mailbox refused the login, its account is held for <see cref="AccountHoldSecondsAfterRefusedLogin"/> seconds (no further login
/// from a recheck, so a changed password never runs into a lockout at the provider); one recheck asks the mailbox at most
/// <see cref="MailboxTimeoutSeconds"/> seconds.
/// </summary>
public static class NoteRecheckDefaults
{
    public const int MinSecondsPerNote = 15;
    public const int MaxPerWindow = 12;
    public const int WindowSeconds = 60;
    public const int AccountHoldSecondsAfterRefusedLogin = 600;
    public const int MailboxTimeoutSeconds = 30;
}
