// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The chat note one recheck on the owner's return asks about (feature F37).
/// </summary>
/// <param name="AccountId">The account of its message reference</param>
/// <param name="Candidate">The note as a Telegram or Slack pass would list it</param>
/// <param name="IsDone">True when the owner marked the note done; a pass does not check such a note, nor does a recheck</param>
public sealed record ChatRecheckTarget(Guid AccountId, ChatReadStateCandidate Candidate, bool IsDone);
