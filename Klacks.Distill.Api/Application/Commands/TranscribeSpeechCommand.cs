// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Turns one recording into text with the stored engine. The audio is passed on and never stored or logged.
/// </summary>
/// <param name="Wav">The audio, a checked PCM mono 16-bit WAV file</param>
/// <param name="Language">The language of the speech, one of <see cref="Constants.SpeechRules.Languages"/></param>
/// <param name="Correct">True when the caller asks for the AI correction of the text (the assistant bar)</param>
public sealed record TranscribeSpeechCommand(byte[] Wav, string Language, bool Correct = false) : IRequest<SpeechTranscriptionResult>;
