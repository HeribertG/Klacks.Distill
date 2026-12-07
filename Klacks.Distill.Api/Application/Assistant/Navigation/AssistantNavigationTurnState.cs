// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Navigation;

/// <summary>
/// What the navigation skill asked for in the running turn (one per request scope): at most one "open the add dialog of this kind"
/// per turn. It holds a kind only, never a free target, and changes no data; the turn sends it as the event <c>navigate</c>.
/// </summary>
public sealed class AssistantNavigationTurnState
{
    private bool _used;

    private SourceKind? _pending;

    public void Reset()
    {
        _used = false;
        _pending = null;
    }

    public bool TryRequestAddAccount(SourceKind kind)
    {
        if (_used)
        {
            return false;
        }

        _used = true;
        _pending = kind;
        return true;
    }

    public SourceKind? TakePending()
    {
        var pending = _pending;
        _pending = null;
        return pending;
    }
}
