// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The speech settings that apply now: the stored row, or the defaults when nothing is stored.
/// </summary>
/// <param name="Engine">The engine for speech input; <c>None</c> switches speech off</param>
/// <param name="SpokenReplies">Whether answers are read aloud</param>
/// <param name="ReplyVoice">The voice that reads them</param>
/// <param name="AiCorrection">Whether the recognised text of the assistant bar goes to the default model for a correction</param>
/// <param name="Cleanup">Whether the recognised German text of the assistant bar goes to the local cleanup service</param>
public sealed record EffectiveSpeechSettings(SpeechEngine Engine, bool SpokenReplies, string ReplyVoice, bool AiCorrection = true, bool Cleanup = false);
