// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// The process-wide recheck gate behind one lock: the accounts held after a refused login with the end of their hold, the last
/// recheck time per note and the times of all rechecks of the last window. Entries past their limit are dropped on every call, so
/// the gate stays as small as the rechecks of the last minute and the accounts held now.
/// A refusal is not counted. Singleton.
/// </summary>
public sealed class NoteRecheckGate : INoteRecheckGate
{
    private const int MinWaitSeconds = 1;

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, DateTime> _lastPerNote = [];
    private readonly Queue<DateTime> _all = new();
    private readonly Dictionary<Guid, DateTime> _heldUntil = [];

    public void HoldAccount(Guid accountId, DateTime nowUtc)
    {
        lock (_gate)
        {
            _heldUntil[accountId] = nowUtc.AddSeconds(NoteRecheckDefaults.AccountHoldSecondsAfterRefusedLogin);
        }
    }

    public bool TryEnter(Guid accountId, Guid messageRefId, DateTime nowUtc, out int retryAfterSeconds)
    {
        var noteFloor = nowUtc.AddSeconds(-NoteRecheckDefaults.MinSecondsPerNote);
        var windowFloor = nowUtc.AddSeconds(-NoteRecheckDefaults.WindowSeconds);
        lock (_gate)
        {
            foreach (var stale in _lastPerNote.Where(pair => pair.Value <= noteFloor).Select(pair => pair.Key).ToList())
            {
                _lastPerNote.Remove(stale);
            }

            while (_all.Count > 0 && _all.Peek() <= windowFloor)
            {
                _all.Dequeue();
            }

            foreach (var released in _heldUntil.Where(pair => pair.Value <= nowUtc).Select(pair => pair.Key).ToList())
            {
                _heldUntil.Remove(released);
            }

            if (_heldUntil.TryGetValue(accountId, out var heldUntil))
            {
                retryAfterSeconds = WaitUntil(heldUntil, nowUtc);
                return false;
            }

            if (_lastPerNote.TryGetValue(messageRefId, out var last))
            {
                retryAfterSeconds = WaitUntil(last.AddSeconds(NoteRecheckDefaults.MinSecondsPerNote), nowUtc);
                return false;
            }

            if (_all.Count >= NoteRecheckDefaults.MaxPerWindow)
            {
                retryAfterSeconds = WaitUntil(_all.Peek().AddSeconds(NoteRecheckDefaults.WindowSeconds), nowUtc);
                return false;
            }

            _lastPerNote[messageRefId] = nowUtc;
            _all.Enqueue(nowUtc);
            retryAfterSeconds = 0;
            return true;
        }
    }

    private static int WaitUntil(DateTime openUtc, DateTime nowUtc) =>
        Math.Max(MinWaitSeconds, (int)Math.Ceiling((openUtc - nowUtc).TotalSeconds));
}
