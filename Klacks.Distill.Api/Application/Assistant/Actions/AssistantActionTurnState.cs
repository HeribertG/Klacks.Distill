// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// What the action skills did in the running turn (one per request scope): which kinds were called (each at most once per turn), the
/// proposal that ends the turn, and the direct actions that ran, whose cards the turn sends after the skill call.
/// </summary>
public sealed class AssistantActionTurnState
{
    private readonly HashSet<AssistantActionKind> _used = [];
    private readonly List<AssistantActionExecution> _executed = [];

    public AssistantActionProposal? Proposal { get; private set; }

    public bool TryUse(AssistantActionKind kind) => _used.Add(kind);

    public void Reset()
    {
        _used.Clear();
        _executed.Clear();
        Proposal = null;
    }

    public void Proposed(AssistantActionProposal proposal) => Proposal = proposal;

    public void Ran(AssistantActionExecution execution) => _executed.Add(execution);

    public IReadOnlyList<AssistantActionExecution> TakeExecuted()
    {
        var taken = _executed.ToList();
        _executed.Clear();
        return taken;
    }
}
