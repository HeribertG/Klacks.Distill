// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The settings get_token_budget does not report: the language of new notes, whether answers are read aloud and the voice. Codes and
/// flags only.
/// </summary>
/// <param name="NoteLanguage">The short language code new notes are written in</param>
/// <param name="SpokenReplies">Whether answers are read aloud</param>
/// <param name="ReplyVoice">The voice that reads them, one of the ten voice ids</param>
public sealed record AssistantStateResult(string NoteLanguage, bool SpokenReplies, string ReplyVoice);
