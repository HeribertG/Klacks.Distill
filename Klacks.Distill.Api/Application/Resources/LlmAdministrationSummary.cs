// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the operator of the installation decided about the AI settings.
/// </summary>
/// <param name="ProviderSettingsLocked">True when the IT locked the AI provider settings of this installation</param>
public sealed record LlmAdministrationSummary(bool ProviderSettingsLocked);
