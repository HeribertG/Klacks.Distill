// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a message is to its recipient. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum NoteKind
{
    Request = 0,
    Reply = 1,
    Notification = 2,
}
