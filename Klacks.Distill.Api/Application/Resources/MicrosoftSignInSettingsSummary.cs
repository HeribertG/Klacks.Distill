// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the settings page shows about the Microsoft sign-in.
/// </summary>
/// <param name="Ready">Whether a usable application id applies at the moment (the own one, else the configured one)</param>
/// <param name="OwnClientId">The id the owner entered in the browser; null when the configured id applies</param>
public sealed record MicrosoftSignInSettingsSummary(bool Ready, string? OwnClientId);
