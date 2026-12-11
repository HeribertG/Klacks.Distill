// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The briefing settings for the settings page.
/// </summary>
/// <param name="SentenceEnabled">Whether the distiller writes the briefing sentence of each new note</param>
/// <param name="PauseHours">Effective hours since the last look after which the briefing is offered</param>
public sealed record BriefingSettingsSummary(bool SentenceEnabled, int PauseHours);
