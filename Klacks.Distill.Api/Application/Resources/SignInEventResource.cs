// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One row of the sign-in log as the page "Sicherheit / Anmeldungen" shows it. Carries no session id, only whether the step concerns
/// the session of the asking browser.
/// </summary>
/// <param name="OccurredUtc">When it happened</param>
/// <param name="Kind">What happened</param>
/// <param name="Outcome">How it ended</param>
/// <param name="Method">The sign-in method, when one applies</param>
/// <param name="Ip">The client address, or null when the server did not know it</param>
/// <param name="Platform">The platform from the closed vocabulary</param>
/// <param name="Browser">The browser from the closed vocabulary</param>
/// <param name="CurrentSession">True when the step concerns the session of the asking request</param>
public sealed record SignInEventResource(
    DateTime OccurredUtc,
    SignInEventKind Kind,
    SignInEventOutcome Outcome,
    OwnerAuthMethod? Method,
    string? Ip,
    DevicePlatform Platform,
    DeviceBrowser Browser,
    bool CurrentSession);
