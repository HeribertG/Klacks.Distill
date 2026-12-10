// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How the UI gets the address of an open link: in the note list itself, or by asking the open-link route at the moment of the click.
/// <see cref="SetUp"/>: there is no address yet, the open links of the note's Microsoft mailbox must be set up first (the UI offers
/// that setup; the open-link route refuses such a note with the not-set-up or needs-renewal kind).
/// Serialised as its name; append new values at the end, never renumber.
/// </summary>
public enum NoteOpenVia
{
    Direct = 0,
    OnRequest = 1,
    SetUp = 2,
}
