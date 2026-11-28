// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The computed state of a note and why it is there.
/// </summary>
/// <param name="State">Open, stepped back or done</param>
/// <param name="Reason">The reason shown as a badge; null for an open note that is neither read nor kept open</param>
public sealed record NoteStateVerdict(NoteState State, NoteStateReason? Reason);
