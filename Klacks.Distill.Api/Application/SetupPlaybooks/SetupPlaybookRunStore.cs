// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Holds the one run of a setup playbook, in memory: Distill has one owner, and a restart forgets the run as it forgets the open
/// dialog. Every read and change happens under one lock, so the run itself needs none. <see cref="Decide{TResult}"/> checks and
/// changes in one step, for a caller whose change depends on what the run is right now. A run nobody moved for longer than
/// <see cref="SetupPlaybookDefaults.RunIdleMinutes"/> is gone: a tab closed in the middle of the guide never ends its run, and the
/// assistant must not read a step nobody stands at. A start, a change and a decision count as moving it, also when the
/// change or the decision leaves the run as it was (a report that does not concern it, a refused pick); a read does not. A start
/// keeps the run it finds when that run is of the same kind and awaits the check of a mailbox saved in it (a reloaded page must not
/// lose what holds the channel guide at the kind); any other run is replaced.
/// </summary>
/// <param name="time">The clock the idle limit is measured with</param>
public sealed class SetupPlaybookRunStore(TimeProvider time)
{
    private static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(SetupPlaybookDefaults.RunIdleMinutes);

    private readonly Lock _gate = new();
    private SetupPlaybookRun? _run;
    private DateTimeOffset _movedUtc;

    public void Start(SetupPlaybookRun run)
    {
        lock (_gate)
        {
            if (Live() is not { AwaitsCheck: true } held || held.Playbook.Kind != run.Playbook.Kind)
            {
                _run = run;
            }

            _movedUtc = time.GetUtcNow();
        }
    }

    public void End()
    {
        lock (_gate)
        {
            _run = null;
        }
    }

    public TResult Read<TResult>(Func<SetupPlaybookRun?, TResult> read)
    {
        lock (_gate)
        {
            return read(Live());
        }
    }

    public TResult Decide<TResult>(Func<SetupPlaybookRun?, TResult> decide)
    {
        lock (_gate)
        {
            return decide(Moved());
        }
    }

    public void Change(Action<SetupPlaybookRun> change)
    {
        lock (_gate)
        {
            if (Moved() is { } run)
            {
                change(run);
            }
        }
    }

    private SetupPlaybookRun? Live()
    {
        if (_run is not null && time.GetUtcNow() - _movedUtc > IdleLimit)
        {
            _run = null;
        }

        return _run;
    }

    private SetupPlaybookRun? Moved()
    {
        if (Live() is not null)
        {
            _movedUtc = time.GetUtcNow();
        }

        return _run;
    }
}
