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
/// saved mailbox moves it again, so a dialog opened later cannot make it await a check anew. A failure can raise the fallback (the free AI
/// takes over), once per step and reason and never while another one waits to be taken: an error nobody explains, the same error
/// <see cref="SetupPlaybookDefaults.LoopLimit"/> times in a row, <see cref="SetupPlaybookDefaults.UnknownProviderFailureLimit"/>
/// failures of the general mail playbook beside rejected passwords, and a rejected password of the mailbox whose sign-in halt the
/// owner released. The sign-in halt itself raises nothing: it marks the run as halted for one mailbox until that mailbox is
/// released, forgotten or the step ends. Forgetting a mailbox also forgets the failure it caused. The run remembers the id of the
/// last code sign-in or link started in it, so the end of another one is not taken for its own. The run holds no address, no host
/// and no credential. It is not thread-safe by itself; <see cref="SetupPlaybookRunStore"/> guards it.
/// </summary>
/// <param name="playbook">The playbook the run starts with</param>
public sealed class SetupPlaybookRun(SetupPlaybook playbook)
{
    private readonly List<string> _recent = [];
    private readonly HashSet<Guid> _saved = [];
    private readonly HashSet<(SetupFallbackReason Reason, string StepId)> _raised = [];
    private string? _pendingCode;
    private int _failuresBesideSignIn;
    private Guid? _failedAccount;
    private Guid? _attempt;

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

    public bool Halted { get; private set; }

    public Guid? HaltedAccountId { get; private set; }

    public bool HaltReleased { get; private set; }

    public SetupFallbackReason? PendingFallback { get; private set; }

    public SetupFallbackReason? LastFallback { get; private set; }

    public int FallbackSerial { get; private set; }

    public void Saved(Guid accountId)
    {
        if (!Finished)
        {
            _saved.Add(accountId);
        }
    }

    public bool Holds(Guid accountId) => _saved.Contains(accountId);

    public void Forget(Guid accountId)
    {
        if (!_saved.Remove(accountId))
        {
            return;
        }

        if (accountId == HaltedAccountId)
        {
            LiftHalt();
        }

        if (accountId == _failedAccount)
        {
            ResetCounters();
        }
    }

    public void Started(Guid attemptId)
    {
        if (!Finished)
        {
            _attempt = attemptId;
        }
    }

    public bool IsAttempt(Guid attemptId) => _attempt == attemptId;

    public void EndAttempt() => _attempt = null;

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

    public void Fail(string code, bool explained = true, Guid? accountId = null)
    {
        if (Finished)
        {
            return;
        }

        SameErrorCount = code == LastErrorCode ? SameErrorCount + 1 : 1;
        LastErrorCode = code;
        FailuresInStep++;
        _failedAccount = accountId;
        _recent.Add(code);
        if (_recent.Count > SetupPlaybookDefaults.RecentErrorLimit)
        {
            _recent.RemoveAt(0);
        }

        if (code == SetupErrorCodes.SignInHalted)
        {
            Halted = true;
            HaltReleased = false;
            HaltedAccountId = accountId ?? HaltedAccountId;
            return;
        }

        if (code != SetupErrorCodes.AuthenticationFailed)
        {
            _failuresBesideSignIn++;
        }
        else if (HaltReleased && accountId == HaltedAccountId)
        {
            HaltReleased = false;
            Halted = true;
            Raise(SetupFallbackReason.SignInHaltPassed, code);
            return;
        }

        if (!explained)
        {
            Raise(SetupFallbackReason.MissingExplanation, code);
            return;
        }

        if (SameErrorCount >= SetupPlaybookDefaults.LoopLimit)
        {
            Raise(SetupFallbackReason.Loop, code);
            return;
        }

        if (Playbook.Key == SetupPlaybookKeys.MailGeneric && _failuresBesideSignIn >= SetupPlaybookDefaults.UnknownProviderFailureLimit)
        {
            Raise(SetupFallbackReason.UnknownProvider, code);
        }
    }

    public void ReleaseHalt(Guid accountId)
    {
        if (!Halted || accountId != HaltedAccountId)
        {
            return;
        }

        Halted = false;
        HaltReleased = true;
    }

    public SetupFallbackTaken? TakeFallback()
    {
        if (PendingFallback is not { } reason || _pendingCode is not { } code)
        {
            return null;
        }

        PendingFallback = null;
        _pendingCode = null;
        return new SetupFallbackTaken(reason, code);
    }

    private void Raise(SetupFallbackReason reason, string code)
    {
        if (PendingFallback is not null || !_raised.Add((reason, Step?.Id ?? string.Empty)))
        {
            return;
        }

        PendingFallback = reason;
        LastFallback = reason;
        _pendingCode = code;
        FallbackSerial++;
    }

    private void LiftHalt()
    {
        Halted = false;
        HaltReleased = false;
        HaltedAccountId = null;
    }

    private void ResetCounters()
    {
        LastErrorCode = null;
        SameErrorCount = 0;
        FailuresInStep = 0;
        PendingFallback = null;
        LastFallback = null;
        _pendingCode = null;
        _failuresBesideSignIn = 0;
        _failedAccount = null;
        LiftHalt();
    }
}
