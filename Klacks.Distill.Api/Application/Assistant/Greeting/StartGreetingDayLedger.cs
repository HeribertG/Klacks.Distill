// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The memory of the start greeting for the installation day (registered as a singleton, kept in memory, not in the database): who got
/// the full greeting of the day, and how many model calls the day has seen. The claim of the full greeting is given once per day and
/// atomically, so two tabs asking at the same moment cannot both get it. A greeting that was shown (also a template after a failed or slow
/// model) keeps its claim; the claim is given back only when the request ended without a greeting (an error or a client that went
/// away), so the next request can still get the full one. The model calls stay counted even then. After a restart of
/// Distill the memory is empty, so one more full greeting may come that day; the limit of model calls is held in the same memory and
/// is lost the same way. A new day empties the memory.
/// </summary>

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

public sealed class StartGreetingDayLedger
{
    private readonly object _gate = new();
    private DateOnly _day;
    private bool _fullClaimed;
    private int _modelCalls;

    public bool TryClaimFull(DateOnly day)
    {
        lock (_gate)
        {
            Roll(day);
            if (_fullClaimed)
            {
                return false;
            }

            _fullClaimed = true;
            return true;
        }
    }

    public void ReleaseFull(DateOnly day)
    {
        lock (_gate)
        {
            if (day == _day)
            {
                _fullClaimed = false;
            }
        }
    }

    public bool TryReserveModelCall(DateOnly day)
    {
        lock (_gate)
        {
            Roll(day);
            if (_modelCalls >= StartGreetingDefaults.MaxModelCallsPerDay)
            {
                return false;
            }

            _modelCalls++;
            return true;
        }
    }

    private void Roll(DateOnly day)
    {
        if (day == _day)
        {
            return;
        }

        _day = day;
        _fullClaimed = false;
        _modelCalls = 0;
    }
}
