// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// Lets one assistant turn run at a time in this process (registered as a singleton): the owner may have several tabs open, but one
/// answer is written at a time. TryEnter never waits; the caller that got true must call Exit exactly once.
/// </summary>
public sealed class AssistantTurnGate
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public bool TryEnter() => _gate.Wait(0);

    public void Exit() => _gate.Release();
}
