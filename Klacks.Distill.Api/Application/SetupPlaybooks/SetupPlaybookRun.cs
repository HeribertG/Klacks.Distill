// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// The one playbook the owner is in, with the current step and the failure counters. A pure state machine without input or output:
/// a signal ends the first step from the current one on that waits for it (so a signal of a later step skips ahead, and one no step
/// waits for is ignored); <see cref="Reenter"/> is for a step the owner does again in a new dialog and goes to the place after it
/// wherever the run stood; a failure counts the identical errors in a row and all failures of the step, and a success or another step
/// resets both; a finished run records no failure. Switching to another playbook of the same kind keeps the place after the first step.
/// The run remembers the ids of the mailboxes saved in it: until it is finished it awaits their check, which holds the channel guide
/// at the kind, and <see cref="Finish"/> ends it wherever it stands. A finished run stays finished: no signal, re-entry, switch or
/// saved mailbox moves it again, so a dialog opened later cannot make it await a check anew. The run holds no address, no host and no credential. It is not thread-safe by itself; <see cref="SetupPlaybookRunStore"/> guards it.
/// </summary>
/// <param name="playbook">The playbook the run starts with</param>
public sealed class SetupPlaybookRun(SetupPlaybook playbook)
{
    private readonly List<string> _recent = [];
    private readonly HashSet<Guid> _saved = [];

    public SetupPlaybook Playbook { get; private set; } = playbook;

    public int StepIndex { get; private set; }

    public bool Finished => StepIndex >= Playbook.Steps.Count;

    public SetupPlaybookStep? Step => Finished ? null : Playbook.Steps[StepIndex];

    public SetupPlaybookStep? Next => StepIndex + 1 < Playbook.Steps.Count ? Playbook.Steps[StepIndex + 1] : null;

    public string? LastErrorCode { get; private set; }

    public int SameErrorCount { get; private set; }

    public int FailuresInStep { get; private set; }

    public IReadOnlyList<string> RecentErrorCodes => _recent;

    public bool AwaitsCheck => !Finished && _saved.Count > 0;

    public void Saved(Guid accountId)
    {
        if (!Finished)
        {
            _saved.Add(accountId);
        }
    }

    public bool Holds(Guid accountId) => _saved.Contains(accountId);

    public void Forget(Guid accountId) => _saved.Remove(accountId);

    public void Finish()
    {
        StepIndex = Playbook.Steps.Count;
        ResetCounters();
    }

    public void SwitchTo(SetupPlaybook other)
    {
        if (other.Kind != Playbook.Kind)
        {
            throw new InvalidOperationException($"The playbook '{other.Key}' is of another kind than the run.");
        }

        if (Finished || other.Key == Playbook.Key)
        {
            return;
        }

        var pastFirstStep = StepIndex > 0;
        Playbook = other;
        StepIndex = pastFirstStep ? Math.Min(1, other.Steps.Count) : 0;
        ResetCounters();
    }

    public void Signal(SetupSignalKind kind)
    {
        for (var index = StepIndex; index < Playbook.Steps.Count; index++)
        {
            if (Playbook.Steps[index].DoneOn != kind)
            {
                continue;
            }

            StepIndex = index + 1;
            ResetCounters();
            return;
        }
    }

    public void Reenter(SetupSignalKind kind)
    {
        if (Finished)
        {
            return;
        }

        for (var index = 0; index < Playbook.Steps.Count; index++)
        {
            if (Playbook.Steps[index].DoneOn != kind)
            {
                continue;
            }

            if (StepIndex != index + 1)
            {
                StepIndex = index + 1;
                ResetCounters();
            }

            return;
        }
    }

    public void Fail(string code)
    {
        if (Finished)
        {
            return;
        }

        SameErrorCount = code == LastErrorCode ? SameErrorCount + 1 : 1;
        LastErrorCode = code;
        FailuresInStep++;
        _recent.Add(code);
        if (_recent.Count > SetupPlaybookDefaults.RecentErrorLimit)
        {
            _recent.RemoveAt(0);
        }
    }

    private void ResetCounters()
    {
        LastErrorCode = null;
        SameErrorCount = 0;
        FailuresInStep = 0;
    }
}
