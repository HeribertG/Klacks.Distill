// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of a successful transcription.
/// </summary>
/// <param name="Text">The recognised text, cleaned of control characters and cut to <see cref="Constants.SpeechRules.MaxTextLength"/></param>
/// <param name="BeforeCleanup">The text before the local cleanup, cleaned the same way, when the cleanup changed it; null otherwise
/// (the assistant bar offers it with "Original einsetzen"); left out of the JSON when null</param>
public sealed record SpeechTranscription(
    string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? BeforeCleanup = null);
