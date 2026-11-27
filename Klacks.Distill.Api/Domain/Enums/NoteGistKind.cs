// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the gist of a note is, so a client can tell the other person's words from Distill's own text. A note written by a model always
/// has <see cref="Summary"/>; a note written without AI never has it. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum NoteGistKind
{
    /// <summary>
    /// The summary a model wrote.
    /// </summary>
    Summary = 0,

    /// <summary>
    /// The first characters of the other person's message, unchanged apart from the cut.
    /// </summary>
    Preview = 1,

    /// <summary>
    /// Distill's own fixed sentence from a template, such as "Anna wrote to you directly."
    /// </summary>
    Template = 2,

    /// <summary>
    /// A label key (<c>preview.photo</c>, <c>preview.file</c>, …) of a message without text, for the client to translate.
    /// </summary>
    ContentLabel = 3,
}
