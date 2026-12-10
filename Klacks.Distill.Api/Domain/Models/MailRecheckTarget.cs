// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The note one recheck on the owner's return asks about.
/// </summary>
/// <param name="AccountId">The account of its message reference</param>
/// <param name="Candidate">Its external id, stored read state and Message-ID, as a pass would list it</param>
/// <param name="IsDone">True when the owner marked the note done; a pass does not check such a note, nor does a recheck</param>
public sealed record MailRecheckTarget(Guid AccountId, MailReadStateCandidate Candidate, bool IsDone);
