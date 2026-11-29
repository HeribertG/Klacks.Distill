// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Which engine turns the owner's speech into text. <c>None</c> is the default (no speech input); <c>LocalStt</c> is the owner's
/// own speech service (Klacks.Stt) that Distill reaches at the stored address. Stored as its number: never reorder or renumber.
/// </summary>
public enum SpeechEngine
{
    None = 0,
    LocalStt = 1,
}
