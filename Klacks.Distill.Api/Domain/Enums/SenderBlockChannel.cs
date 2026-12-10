// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The kind of source a sender block rule applies to. Only <see cref="Mail"/> exists today; a messenger kind may be added later. Stored
/// as a number: append new values at the end, never renumber.
/// </summary>
public enum SenderBlockChannel
{
    Mail = 0,
}
