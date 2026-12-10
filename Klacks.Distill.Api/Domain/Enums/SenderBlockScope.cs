// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What the sender of a block rule names: one exact address (the default) or a whole domain, which the owner has to choose on purpose.
/// Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum SenderBlockScope
{
    Address = 0,
    Domain = 1,
}
