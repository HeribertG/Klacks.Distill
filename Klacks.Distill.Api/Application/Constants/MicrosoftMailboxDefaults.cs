// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Fixed values of a Microsoft mailbox (Outlook.com, Hotmail and Microsoft 365 share the IMAP host), of its access token and the
/// bounds of a pending sign-in. <see cref="NewAccountLockKey"/> is the key of the one process-wide lock (in the account lock table of
/// the access token cache) that serialises the duplicate check and the insert of a new Microsoft account; it can never be an account id.
/// </summary>
public static class MicrosoftMailboxDefaults
{
    public const int AccessTokenSafetyMarginMinutes = 5;
    public const string ImapHost = "outlook.office365.com";
    public const int ImapPort = 993;
    public const string Folder = "INBOX";
    public const int MaxPendingSignIns = 3;
    public const int MinIntervalSeconds = 1;
    public const int SlowDownStepSeconds = 5;
    public const int MaxSignInLifetimeSeconds = 900;

    public static readonly Guid NewAccountLockKey = Guid.Empty;
}
