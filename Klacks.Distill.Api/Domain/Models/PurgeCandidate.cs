// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One message reference the retention purge looks at, with what the rule needs from its account. Ids, state and times only, never
/// a sender, a subject, a Message-ID or a text.
/// </summary>
/// <param name="MessageRefId">The reference</param>
/// <param name="State">The reference's state</param>
/// <param name="AccountKind">The kind of the reference's account: decides chat or mail</param>
/// <param name="ExternalId">The reference's external id (for mail: UID validity and UID)</param>
/// <param name="ReceivedUtc">When the source says the message was sent (decides a chat reference against the floor)</param>
/// <param name="HasNote">Whether a note row of this reference exists</param>
/// <param name="AccountUidValidity">The UID validity stored with the reference's account (mail only; null when none)</param>
/// <param name="AccountLastSeenUid">The mailbox position stored with the reference's account (mail only; null when none)</param>
public sealed record PurgeCandidate(
    Guid MessageRefId,
    ProcessingState State,
    SourceKind AccountKind,
    string ExternalId,
    DateTime ReceivedUtc,
    bool HasNote,
    long? AccountUidValidity,
    long? AccountLastSeenUid);
