// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of a successful transcription.
/// </summary>
/// <param name="Text">The recognised text, cleaned of control characters and cut to <see cref="Constants.SpeechRules.MaxTextLength"/></param>
public sealed record SpeechTranscription(string Text);
