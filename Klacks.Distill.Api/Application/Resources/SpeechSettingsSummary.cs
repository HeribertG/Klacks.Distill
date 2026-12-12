// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The speech settings as the web UI sees them: the ones that apply, the defaults when nothing is stored.
/// </summary>
/// <param name="Engine">The engine for speech input; <c>LocalStt</c> when nothing is stored</param>
/// <param name="SpokenReplies">Whether answers are read aloud</param>
/// <param name="ReplyVoice">The voice that reads them</param>
/// <param name="AiCorrection">Whether the recognised text of the assistant bar is corrected by the default model; on when nothing is stored</param>
/// <param name="Cleanup">Whether the recognised German text of the assistant bar is cleaned by the local cleanup service; off when nothing is stored</param>
/// <param name="CleanupService">Whether a local cleanup service is configured and answers its health check</param>
/// <param name="CleanupOftenSlow">True while at least half of the recent cleanups ran into the time limit (the text then stayed as recognised)</param>
public sealed record SpeechSettingsSummary(
    SpeechEngine Engine,
    bool SpokenReplies,
    string ReplyVoice,
    bool AiCorrection,
    bool Cleanup,
    SpeechCleanupServiceState CleanupService,
    bool CleanupOftenSlow);
