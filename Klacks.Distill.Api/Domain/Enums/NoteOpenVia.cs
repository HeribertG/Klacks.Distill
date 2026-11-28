// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How the UI gets the address of an open link: in the note list itself, or by asking the open-link route at the moment of the click.
/// Serialised as its name; append new values at the end, never renumber.
/// </summary>
public enum NoteOpenVia
{
    Direct = 0,
    OnRequest = 1,
}
