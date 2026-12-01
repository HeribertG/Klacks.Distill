// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Who wrote a message of the assistant history: the owner or the assistant. Stored as a small integer: append new values at the end,
/// never renumber.
/// </summary>
public enum AssistantRole : short
{
    User = 0,
    Assistant = 1,
}
