// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Builds the "open in the original application" link of one source kind. Pure: no network, no message content; null when an
/// identifier is missing or outside the allowed alphabet.
/// </summary>
public interface INoteLinkBuilder
{
    SourceKind Kind { get; }

    string? Build(NoteLinkSource source);

    /// <summary>
    /// The open link with its kind and how the UI gets it; null when the source gives none.
    /// </summary>
    NoteOpenLink? Link(NoteLinkSource source);
}
