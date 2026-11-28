// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the caller learns when a Microsoft sign-in is stored. Never carries a code or a token.
/// </summary>
/// <param name="AccountId">The created or renewed account</param>
/// <param name="Renewed">True when the sign-in of an existing account was renewed, false when a new account was created</param>
/// <param name="MailboxVerified">True when the mail server accepted the login with the new access token before the sign-in was
/// saved; false when the mail server could not be checked and the sign-in was saved unchecked</param>
/// <param name="OpenLinksEnabled">True when the open links in Outlook are now set up (the sign-in was for them)</param>
public sealed record MicrosoftSignInCompleted(Guid AccountId, bool Renewed, bool MailboxVerified, bool OpenLinksEnabled = false);
