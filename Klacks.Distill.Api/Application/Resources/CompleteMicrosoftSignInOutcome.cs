// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <param name="Result">The kind of outcome</param>
/// <param name="AccountId">The created or renewed account, only when completed</param>
/// <param name="Renewed">True when the sign-in of an existing account was renewed, false when a new account was created</param>
/// <param name="MailboxVerified">True when the mail server accepted the login with the new access token before the sign-in was saved;
/// false when the mail server could not be checked (it was unreachable or failed otherwise) and the sign-in was saved unchecked</param>
/// <param name="OpenLinksEnabled">True when an open-link sign-in was proven and stored</param>
public sealed record CompleteMicrosoftSignInOutcome(
    CompleteMicrosoftSignInResult Result, Guid? AccountId, bool Renewed = false, bool MailboxVerified = false, bool OpenLinksEnabled = false);
