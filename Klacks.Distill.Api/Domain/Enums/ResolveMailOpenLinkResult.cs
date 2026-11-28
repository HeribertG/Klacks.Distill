// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The outcome kind of one open-link request; the refusal kind of <see cref="Refused"/> is carried next to it.
/// </summary>
public enum ResolveMailOpenLinkResult
{
    Resolved = 0,
    NoteNotFound = 1,
    Refused = 2,
}
