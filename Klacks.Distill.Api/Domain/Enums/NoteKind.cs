// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What a message is to its recipient. The kinds can overlap; the first that fits wins, in the order Request, Reply,
/// Notification. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum NoteKind
{
    /// <summary>
    /// Someone wants something from the recipient (also automatically, such as "confirm your sign-up"), even if the message is
    /// also a reply. Wins over <see cref="Reply"/>.
    /// </summary>
    Request = 0,

    /// <summary>
    /// Someone answers something the recipient sent and wants nothing, for example a refusal or a thank-you.
    /// </summary>
    Reply = 1,

    /// <summary>
    /// Everything that is neither a request nor a reply.
    /// </summary>
    Notification = 2,
}
