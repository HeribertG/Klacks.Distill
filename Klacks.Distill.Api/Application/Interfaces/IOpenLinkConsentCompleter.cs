// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Ends an open-link sign-in for which Microsoft issued tokens: proves that the new refresh token serves this mailbox, then stores it.
/// Never cancellable by the caller (Microsoft accepts a device code only once).
/// </summary>
public interface IOpenLinkConsentCompleter
{
    Task<CompleteMicrosoftSignInOutcome> CompleteAsync(PendingMicrosoftSignIn signIn, MicrosoftTokens tokens);
}
