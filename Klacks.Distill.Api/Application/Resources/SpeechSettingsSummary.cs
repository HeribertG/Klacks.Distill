// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The speech settings as the web UI sees them; the access key itself is never part of it.
/// </summary>
/// <param name="Engine">The engine for speech input; <c>None</c> when nothing is stored</param>
/// <param name="LocalSttUrl">Normalised address of the local speech service; null when none is stored</param>
/// <param name="HasApiKey">Whether an access key is stored</param>
/// <param name="SpokenReplies">Whether answers are read aloud; on when nothing is stored</param>
/// <param name="ReplyVoice">The voice that reads them</param>
public sealed record SpeechSettingsSummary(SpeechEngine Engine, string? LocalSttUrl, bool HasApiKey, bool SpokenReplies, string ReplyVoice);
