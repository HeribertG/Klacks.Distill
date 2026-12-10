// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The in-memory gate in front of the recheck of mail notes: at most one recheck per note in
/// <see cref="NoteRecheckDefaults.MinSecondsPerNote"/> seconds and at most <see cref="NoteRecheckDefaults.MaxPerWindow"/> rechecks in
/// all per rolling <see cref="NoteRecheckDefaults.WindowSeconds"/> seconds, and none for an account held after a refused login
/// (<see cref="HoldAccount"/>). Lost on restart. Thread-safe.
/// </summary>
public interface INoteRecheckGate
{
    /// <param name="accountId">The id of the note's account</param>
    /// <param name="messageRefId">The note's message reference id</param>
    /// <param name="nowUtc">Now</param>
    /// <param name="retryAfterSeconds">The whole seconds until a recheck of this note may come through; 0 when it is let through</param>
    /// <returns>True and counted when the recheck may run now; false when the account is held, or this note or all notes together
    /// used their budget</returns>
    bool TryEnter(Guid accountId, Guid messageRefId, DateTime nowUtc, out int retryAfterSeconds);

    /// <summary>
    /// Holds the account for <see cref="NoteRecheckDefaults.AccountHoldSecondsAfterRefusedLogin"/> seconds from now: its mailbox refused
    /// the login, so no recheck logs in again before the hold ends (the regular pass is not affected).
    /// </summary>
    /// <param name="accountId">The id of the account whose login was refused</param>
    /// <param name="nowUtc">Now</param>
    void HoldAccount(Guid accountId, DateTime nowUtc);
}
