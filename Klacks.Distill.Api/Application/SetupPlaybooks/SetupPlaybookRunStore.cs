// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Holds the one run of a setup playbook, in memory: Distill has one owner, and a restart forgets the run as it forgets the open
/// dialog. Every read and change happens under one lock, so the run itself needs none. <see cref="Decide{TResult}"/> checks and
/// changes in one step, for a caller whose change depends on what the run is right now.
/// </summary>
public sealed class SetupPlaybookRunStore
{
    private readonly Lock _gate = new();
    private SetupPlaybookRun? _run;

    public void Start(SetupPlaybookRun run)
    {
        lock (_gate)
        {
            _run = run;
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
            return read(_run);
        }
    }

    public TResult Decide<TResult>(Func<SetupPlaybookRun?, TResult> decide)
    {
        lock (_gate)
        {
            return decide(_run);
        }
    }

    public void Change(Action<SetupPlaybookRun> change)
    {
        lock (_gate)
        {
            if (_run is not null)
            {
                change(_run);
            }
        }
    }
}
